using InventoryAPI.Services;
using System;
using System.Security.Claims;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class StockTransferController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public StockTransferController(InventoryDbContext context)
        {
            _context = context;
        }

        private bool CanEditTransfers =>
            User.IsInRole("Admin") ||
            User.FindFirst("Permissions")?.Value
                ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(p => p == "*" || p == "Accounts.Manage") == true;

        [HttpGet("next-id")]
        public async Task<ActionResult<int>> GetNextId()
        {
            var max = await _context.StockTransfers.MaxAsync(t => (int?)t.Id) ?? 0;
            return Ok(max + 1);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? page = null, [FromQuery] int? pageSize = null, [FromQuery] bool all = false)
        {
            try
            {
                var query = _context.StockTransfers.AsNoTracking();

                var whNames = await _context.Warehouses
                    .AsNoTracking()
                    .ToDictionaryAsync(w => w.Id, w => w.Name ?? "");

                // إذا طلب التقرير أو طلب المستخدم عرض الكل بدون تقسيم صفحات
                if (all || (!page.HasValue && !pageSize.HasValue))
                {
                    var transfersAll = await query
                        .Include(t => t.Items).ThenInclude(i => i.Product)
                        .Include(t => t.Items).ThenInclude(i => i.FinalProduct)
                        .OrderBy(t => t.Id)
                        .AsSplitQuery()
                        .ToListAsync();

                    var resultAll = transfersAll.Select(t => MapTransferDto(t, whNames));
                    return Ok(resultAll);
                }

                // نظام التقسيم إلى صفحات (Pagination)
                int currentPage = page ?? 1;
                int currentPageSize = pageSize ?? 10;
                if (currentPage < 1) currentPage = 1;
                if (currentPageSize < 1) currentPageSize = 10;

                int totalCount = await query.CountAsync();
                int totalPages = (int)Math.Ceiling(totalCount / (double)currentPageSize);

                var transfers = await query
                    .Include(t => t.Items).ThenInclude(i => i.Product)
                    .Include(t => t.Items).ThenInclude(i => i.FinalProduct)
                    .OrderByDescending(t => t.Id)
                    .Skip((currentPage - 1) * currentPageSize)
                    .Take(currentPageSize)
                    .AsSplitQuery()
                    .ToListAsync();

                var items = transfers.Select(t => MapTransferDto(t, whNames));

                return Ok(new
                {
                    data = items,
                    totalCount,
                    totalPages,
                    currentPage,
                    pageSize = currentPageSize
                });
            }
            catch (Exception ex)
            {
                var msg = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(500, new { success = false, message = $"❌ خطأ أثناء الجلب: {msg}" });
            }
        }

        // Read-only diagnostic. Does not repair historical prices or persist RemainingQuantity.
        [HttpGet("fifo-preview")]
        public async Task<IActionResult> PreviewFifo([FromQuery] string productCode, [FromQuery] int warehouseId,
            [FromQuery] decimal quantity, [FromQuery] DateTime? date = null)
        {
            if (string.IsNullOrWhiteSpace(productCode) || warehouseId <= 0 || quantity <= 0)
                return BadRequest(new { success = false, message = "أدخل كود الصنف والمستودع وكمية موجبة." });
            try
            {
                var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Code == productCode);
                if (product == null) return NotFound(new { success = false, message = "الصنف غير موجود." });
                var fifo = new WarehouseTransferFifoService(_context);
                var ledger = await fifo.LoadAsync(product.Id);
                var stock = await _context.WarehouseStocks.AsNoTracking()
                    .Where(x => x.ProductId == product.Id && (x.FinalProductId == null || x.FinalProductId == 0) && x.WarehouseId == warehouseId)
                    .SumAsync(x => (decimal?)x.Quantity) ?? 0m;
                var balance = ledger.Balance(warehouseId);
                var lots = ledger.AvailableNow(warehouseId, product.Unit, null, true);
                var details = lots.Select(x => new { x.Key, x.Date, x.Unit, x.Color, x.Price, x.Remaining }).ToList();
                string? reason = null;
                List<WarehouseFifoLedger.Allocation>? parts = null;
                if (quantity > stock) reason = "الكمية المطلوبة أكبر من الرصيد الحالي.";
                else if (stock != balance) reason = "توجد كمية بلا دفعات تكلفة أو فرق جديد بعد التسوية.";
                else
                {
                    try { parts = ledger.Take(lots, quantity, true); }
                    catch (WarehouseFifoException ex) { reason = ex.Message; }
                }
                return Ok(new { success = true, data = new { productCode, warehouseId, quantity,
                    stockBalance = stock, fifoBalance = balance, canTransfer = parts != null,
                    reason, historicalIssues = ledger.HistoricalIssues, lots = details, allocations = parts,
                    openingAdjustments = fifo.OpeningAdjustmentPreview(product.Id),
                    totalCost = parts == null ? (decimal?)null : WarehouseFifoLedger.Cost(parts) } });
            }
            catch (WarehouseFifoException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var transfer = await _context.StockTransfers
                    .AsNoTracking()
                    .Include(t => t.Items).ThenInclude(i => i.Product)
                    .Include(t => t.Items).ThenInclude(i => i.FinalProduct)
                    .AsSplitQuery()
                    .FirstOrDefaultAsync(t => t.Id == id);

                if (transfer == null)
                    return NotFound(new { success = false, message = "❌ سند التحويل غير موجود." });

                var whNames = await _context.Warehouses
                    .AsNoTracking()
                    .ToDictionaryAsync(w => w.Id, w => w.Name ?? "");

                var result = MapTransferDto(transfer, whNames);

                return Ok(new { success = true, data = result });
            }
            catch (Exception ex)
            {
                var msg = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(500, new { success = false, message = $"❌ خطأ أثناء جلب السند: {msg}" });
            }
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] StockTransfer dto)
        {
            if (!CanEditTransfers)
                return Forbid();

            if (dto == null)
                return BadRequest("⚠️ بيانات سند التحويل غير مرسلة.");

            if (dto.FromWarehouseId <= 0 || dto.ToWarehouseId <= 0)
                return BadRequest("⚠️ اختر المستودع المحول منه والمحول إليه.");

            if (dto.FromWarehouseId == dto.ToWarehouseId)
                return BadRequest("❌ لا يمكن التحويل لنفس المستودع.");

            if (dto.Items == null || !dto.Items.Any())
                return BadRequest("⚠️ لا يوجد أصناف في سند التحويل.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                return BadRequest("⚠️ تأكد من إدخال كمية صحيحة لكل سطر.");

            if (dto.Items.Any(i =>
                    IsFinalProductItem(i)
                        ? !i.FinalProductId.HasValue || i.FinalProductId.Value <= 0
                        : !i.ProductId.HasValue || i.ProductId.Value <= 0))
                return BadRequest("⚠️ تأكد من اختيار الصنف / المنتج لكل سطر.");

            var strategy = _context.Database.CreateExecutionStrategy();

            try
            {
                return await strategy.ExecuteAsync<IActionResult>(async () =>
                {
                    _context.ChangeTracker.Clear();
                    await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                    var fifo = new WarehouseTransferFifoService(_context);

                    try
                    {
                        var existingTransfer = await _context.StockTransfers
                            .Include(t => t.Items)
                            .FirstOrDefaultAsync(t => t.Id == id);

                        if (existingTransfer == null)
                            return NotFound(new { success = false, message = "❌ سند التحويل غير موجود." });

                        var fromWarehouseExists = await _context.Warehouses.AnyAsync(w => w.Id == dto.FromWarehouseId);
                        var toWarehouseExists = await _context.Warehouses.AnyAsync(w => w.Id == dto.ToWarehouseId);

                        if (!fromWarehouseExists)
                            return BadRequest($"❌ المستودع المحول منه غير موجود. Id = {dto.FromWarehouseId}");

                        if (!toWarehouseExists)
                            return BadRequest($"❌ المستودع المحول إليه غير موجود. Id = {dto.ToWarehouseId}");

                        var affectedProducts = existingTransfer.Items.Where(x => x.ProductId.HasValue && !IsFinalProductItem(x))
                            .Select(x => x.ProductId!.Value).Concat(dto.Items.Where(x => x.ProductId.HasValue && !IsFinalProductItem(x)).Select(x => x.ProductId!.Value)).Distinct().ToList();
                        await fifo.EnsureBaselineAsync(affectedProducts);
                        foreach (var oldItem in existingTransfer.Items)
                        {
                            bool isFinalOld = IsFinalProductItem(oldItem);
                            if (isFinalOld)
                            {
                                var fromStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                    s.WarehouseId == existingTransfer.FromWarehouseId &&
                                    s.FinalProductId == oldItem.FinalProductId);
                                if (fromStock != null) fromStock.Quantity += oldItem.Quantity;

                                var toStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                    s.WarehouseId == existingTransfer.ToWarehouseId &&
                                    s.FinalProductId == oldItem.FinalProductId);
                                if (toStock != null) toStock.Quantity -= oldItem.Quantity;
                            }
                            else
                            {
                                var fromStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                    s.WarehouseId == existingTransfer.FromWarehouseId &&
                                    s.ProductId == oldItem.ProductId &&
                                    (s.FinalProductId == null || s.FinalProductId == 0));
                                if (fromStock != null) fromStock.Quantity += oldItem.Quantity;

                                var toStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                    s.WarehouseId == existingTransfer.ToWarehouseId &&
                                    s.ProductId == oldItem.ProductId &&
                                    (s.FinalProductId == null || s.FinalProductId == 0));
                                if (toStock != null) toStock.Quantity -= oldItem.Quantity;
                            }
                        }

                        _context.StockTransferItems.RemoveRange(existingTransfer.Items);
                        existingTransfer.Items = new List<StockTransferItem>();
                        if (_context.ChangeTracker.Entries<WarehouseStock>().Any(x => x.Entity.Quantity < 0))
                            throw new WarehouseFifoException("لا يمكن عكس التحويل؛ كمية المستودع المستلم مستخدمة.");
                        await _context.SaveChangesAsync();
                        await fifo.RebuildAsync(affectedProducts, true);

                        existingTransfer.FromWarehouseId = dto.FromWarehouseId;
                        existingTransfer.ToWarehouseId = dto.ToWarehouseId;
                        existingTransfer.MaterialIssueId = dto.MaterialIssueId > 0 ? dto.MaterialIssueId : null;

                        existingTransfer.WarehouseKeeperName = string.IsNullOrWhiteSpace(dto.WarehouseKeeperName)
                            ? existingTransfer.WarehouseKeeperName
                            : dto.WarehouseKeeperName.Trim();

                        existingTransfer.WarehouseKeeperSignature = string.IsNullOrWhiteSpace(dto.WarehouseKeeperSignature)
                            ? existingTransfer.WarehouseKeeperSignature
                            : dto.WarehouseKeeperSignature.Trim();

                        existingTransfer.TransferDate = dto.TransferDate == default ? existingTransfer.TransferDate : dto.TransferDate;

                        existingTransfer.OperatingOrder = string.IsNullOrWhiteSpace(dto.OperatingOrder)
                            ? existingTransfer.OperatingOrder
                            : dto.OperatingOrder.Trim();

                        existingTransfer.Notes = string.IsNullOrWhiteSpace(dto.Notes)
                            ? existingTransfer.Notes
                            : dto.Notes.Trim();

                        existingTransfer.Items = new List<StockTransferItem>();

                        foreach (var item in dto.Items)
                        {
                            item.FifoAllocationsJson = null;
                            item.FifoTotalCost = null;
                            item.Id = 0;
                            item.StockTransferId = id;
                            item.StockTransfer = null;
                            item.Product = null;
                            item.FinalProduct = null;
                            item.Warehouse = null;
                            item.WarehouseId = dto.FromWarehouseId;
                            bool isFinal = IsFinalProductItem(item);
                            item.ItemType = isFinal ? "FinalProduct" : "Product";
                            item.ColorCode = string.IsNullOrWhiteSpace(item.ColorCode) ? null : item.ColorCode.Trim();

                            if (isFinal)
                            {
                                var finalProductId = item.FinalProductId!.Value;
                                var finalProduct = await _context.FinalProducts
                                    .AsNoTracking()
                                    .Include(x => x.Components)
                                    .Include(x => x.IndirectCosts)
                                    .FirstOrDefaultAsync(x => x.Id == finalProductId);

                                if (finalProduct == null)
                                    return BadRequest($"❌ المنتج التام غير موجود. FinalProductId = {finalProductId}");

                                item.ProductId = null;
                                item.Unit = string.IsNullOrWhiteSpace(item.Unit) ? finalProduct.Unit : item.Unit;
                                item.ItemName = string.IsNullOrWhiteSpace(item.ItemName) ? finalProduct.Name : item.ItemName.Trim();
                                item.ItemCode = string.IsNullOrWhiteSpace(item.ItemCode) ? finalProduct.Code : item.ItemCode.Trim();
                                item.Price = CalculateFinalProductUnitCost(finalProduct);
                                if (item.Price <= 0)
                                    return BadRequest($"تكلفة التصنيع للمنتج {finalProduct.Code} - {finalProduct.Name} غير محددة. راجع مكونات التكلفة قبل التحويل.");

                                var fromStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.FromWarehouseId &&
                                        ws.FinalProductId == finalProductId);

                                if (fromStock == null || fromStock.Quantity < item.Quantity)
                                    return BadRequest($"⚠️ الرصيد غير كاف للمنتج \"{finalProduct.Name}\". المتاح في مستودع التحويل: {fromStock?.Quantity ?? 0}, والمطلوب: {item.Quantity}.");

                                fromStock.Quantity -= item.Quantity;
                            }
                            else
                            {
                                var productId = item.ProductId!.Value;
                                var product = await _context.Products
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(p => p.Id == productId);

                                if (product == null)
                                    return BadRequest($"❌ الصنف غير موجود. ProductId = {productId}");

                                item.FinalProductId = null;
                                item.Unit = string.IsNullOrWhiteSpace(item.Unit) ? product.Unit : item.Unit;
                                item.ItemName = string.IsNullOrWhiteSpace(item.ItemName) ? product.Name : item.ItemName.Trim();
                                item.ItemCode = string.IsNullOrWhiteSpace(item.ItemCode) ? product.Code : item.ItemCode.Trim();

                                var fromStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.FromWarehouseId &&
                                        ws.ProductId == productId &&
                                        (ws.FinalProductId == null || ws.FinalProductId == 0));

                                if (fromStock == null || fromStock.Quantity < item.Quantity)
                                    return BadRequest($"⚠️ رصيد المستودع غير كاف للصنف {product.Name}. المتاح = {fromStock?.Quantity ?? 0}, المطلوب = {item.Quantity}");

                                await fifo.PriceTransferAsync(item, dto.FromWarehouseId, existingTransfer.TransferDate);
                                fromStock.Quantity -= item.Quantity;
                            }

                            existingTransfer.Items.Add(item);
                        }

                        foreach (var item in existingTransfer.Items)
                        {
                            bool isFinal = IsFinalProductItem(item);
                            if (isFinal)
                            {
                                var finalProductId = item.FinalProductId!.Value;
                                var toStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.ToWarehouseId &&
                                        ws.FinalProductId == finalProductId);

                                if (toStock == null)
                                {
                                    _context.WarehouseStocks.Add(new WarehouseStock
                                    {
                                        WarehouseId = dto.ToWarehouseId,
                                        ItemType = "FinalProduct",
                                        FinalProductId = finalProductId,
                                        ProductId = null,
                                        Quantity = item.Quantity
                                    });
                                }
                                else
                                {
                                    toStock.Quantity += item.Quantity;
                                }
                            }
                            else
                            {
                                var productId = item.ProductId!.Value;
                                var toStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.ToWarehouseId &&
                                        ws.ProductId == productId &&
                                        (ws.FinalProductId == null || ws.FinalProductId == 0));

                                if (toStock == null)
                                {
                                    _context.WarehouseStocks.Add(new WarehouseStock
                                    {
                                        WarehouseId = dto.ToWarehouseId,
                                        ItemType = "Product",
                                        ProductId = productId,
                                        FinalProductId = null,
                                        Quantity = item.Quantity
                                    });
                                }
                                else
                                {
                                    toStock.Quantity += item.Quantity;
                                }
                            }
                        }

                        await _context.SaveChangesAsync();
                        await fifo.RebuildAsync(affectedProducts, true);
                        await tx.CommitAsync();

                        var updatedResponse = await BuildTransferResponse(id);
                        return Ok(new { success = true, message = "✅ تم تعديل سند التحويل بنجاح.", data = updatedResponse });
                    }
                    catch
                    {
                        await tx.RollbackAsync();
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                var message = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(ex is WarehouseFifoException ? 400 : 500, new { success = false, message = $"❌ خطأ داخلي أثناء التعديل: {message}" });
            }
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                    var fifo = new WarehouseTransferFifoService(_context);

                try
                {
                    var transfer = await _context.StockTransfers
                        .Include(t => t.Items)
                        .FirstOrDefaultAsync(t => t.Id == id);

                    if (transfer == null)
                        return NotFound(new { success = false, message = "❌ سند التحويل غير موجود." });

                    await fifo.EnsureBaselineAsync(transfer.Items.Where(x => x.ProductId.HasValue && !IsFinalProductItem(x)).Select(x => x.ProductId!.Value));
                    foreach (var item in transfer.Items)
                    {
                        bool isFinal = IsFinalProductItem(item);

                        if (isFinal)
                        {
                            var fromStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == transfer.FromWarehouseId &&
                                s.FinalProductId == item.FinalProductId);
                            if (fromStock != null) fromStock.Quantity += item.Quantity;

                            var toStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == transfer.ToWarehouseId &&
                                s.FinalProductId == item.FinalProductId);
                            if (toStock != null) toStock.Quantity -= item.Quantity;
                        }
                        else
                        {
                            var fromStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == transfer.FromWarehouseId &&
                                s.ProductId == item.ProductId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));
                            if (fromStock != null) fromStock.Quantity += item.Quantity;

                            var toStock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == transfer.ToWarehouseId &&
                                s.ProductId == item.ProductId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));
                            if (toStock != null) toStock.Quantity -= item.Quantity;
                        }
                    }

                    var affectedProducts = transfer.Items.Where(x => x.ProductId.HasValue && !IsFinalProductItem(x)).Select(x => x.ProductId!.Value).ToList();
                    if (_context.ChangeTracker.Entries<WarehouseStock>().Any(x => x.Entity.Quantity < 0))
                        throw new WarehouseFifoException("لا يمكن حذف التحويل؛ كمية المستودع المستلم مستخدمة.");
                    _context.StockTransferItems.RemoveRange(transfer.Items);
                    _context.StockTransfers.Remove(transfer);

                    await _context.SaveChangesAsync();
                    await fifo.RebuildAsync(affectedProducts, true);
                    await tx.CommitAsync();

                    return Ok(new { success = true, message = "✅ تم إلغاء سند التحويل وإعادة الأرصدة لوضعها السابق بنجاح." });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new { success = false, message = $"❌ خطأ أثناء الحذف: {ex.InnerException?.Message ?? ex.Message}" });
                }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] StockTransfer dto)
        {
            if (dto == null)
                return BadRequest("⚠️ بيانات سند التحويل غير مرسلة.");

            if (dto.FromWarehouseId <= 0 || dto.ToWarehouseId <= 0)
                return BadRequest("⚠️ اختر المستودع المحول منه والمحول إليه.");

            if (dto.FromWarehouseId == dto.ToWarehouseId)
                return BadRequest("❌ لا يمكن التحويل لنفس المستودع.");

            if (dto.Items == null || !dto.Items.Any())
                return BadRequest("⚠️ لا يوجد أصناف في سند التحويل.");

            if (dto.Items.Any(i => i.Quantity <= 0))
                return BadRequest("⚠️ تأكد من إدخال كمية صحيحة لكل سطر.");

            if (dto.Items.Any(i =>
                    IsFinalProductItem(i)
                        ? !i.FinalProductId.HasValue || i.FinalProductId.Value <= 0
                        : !i.ProductId.HasValue || i.ProductId.Value <= 0))
                return BadRequest("⚠️ تأكد من اختيار الصنف / المنتج لكل سطر.");

            var strategy = _context.Database.CreateExecutionStrategy();

            try
            {
                return await strategy.ExecuteAsync<IActionResult>(async () =>
                {
                    _context.ChangeTracker.Clear();
                        var maxId = await _context.StockTransfers.MaxAsync(t => (int?)t.Id) ?? 0;
                        var nextId = maxId + 1;
                        await _context.Database.ExecuteSqlRawAsync($"ALTER TABLE stocktransfers AUTO_INCREMENT = {nextId};");

                    await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                    var fifo = new WarehouseTransferFifoService(_context);

                    try
                    {
                        var fromWarehouseExists = await _context.Warehouses.AnyAsync(w => w.Id == dto.FromWarehouseId);
                        var toWarehouseExists = await _context.Warehouses.AnyAsync(w => w.Id == dto.ToWarehouseId);

                        if (!fromWarehouseExists)
                            return BadRequest($"❌ المستودع المحول منه غير موجود. Id = {dto.FromWarehouseId}");

                        if (!toWarehouseExists)
                            return BadRequest($"❌ المستودع المحول إليه غير موجود. Id = {dto.ToWarehouseId}");


                        dto.Id = 0;
                        dto.MaterialIssueId = dto.MaterialIssueId > 0 ? dto.MaterialIssueId : null;
                        dto.TransferDate = dto.TransferDate == default ? DateTime.UtcNow : dto.TransferDate;
                        dto.WarehouseKeeperName = string.IsNullOrWhiteSpace(dto.WarehouseKeeperName) ? null : dto.WarehouseKeeperName.Trim();
                        dto.WarehouseKeeperSignature = string.IsNullOrWhiteSpace(dto.WarehouseKeeperSignature) ? null : dto.WarehouseKeeperSignature.Trim();
                        dto.OperatingOrder = string.IsNullOrWhiteSpace(dto.OperatingOrder) ? null : dto.OperatingOrder.Trim();
                        dto.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

                        foreach (var item in dto.Items)
                        {
                            item.FifoAllocationsJson = null;
                            item.FifoTotalCost = null;
                            item.Id = 0;
                            item.StockTransferId = 0;
                            item.StockTransfer = null;
                            item.Product = null;
                            item.FinalProduct = null;
                            item.Warehouse = null;
                            item.WarehouseId = dto.FromWarehouseId;
                            bool isFinal = IsFinalProductItem(item);
                            item.ItemType = isFinal ? "FinalProduct" : "Product";
                            item.ColorCode = string.IsNullOrWhiteSpace(item.ColorCode) ? null : item.ColorCode.Trim();

                            if (isFinal)
                            {
                                var finalProductId = item.FinalProductId!.Value;
                                var finalProduct = await _context.FinalProducts
                                    .AsNoTracking()
                                    .Include(x => x.Components)
                                    .Include(x => x.IndirectCosts)
                                    .FirstOrDefaultAsync(x => x.Id == finalProductId);

                                if (finalProduct == null)
                                    return BadRequest($"❌ المنتج التام غير موجود. FinalProductId = {finalProductId}");

                                item.ProductId = null;
                                item.Unit = string.IsNullOrWhiteSpace(item.Unit) ? finalProduct.Unit : item.Unit;
                                item.ItemName = string.IsNullOrWhiteSpace(item.ItemName) ? finalProduct.Name : item.ItemName.Trim();
                                item.ItemCode = string.IsNullOrWhiteSpace(item.ItemCode) ? finalProduct.Code : item.ItemCode.Trim();
                                item.Price = CalculateFinalProductUnitCost(finalProduct);
                                if (item.Price <= 0)
                                    return BadRequest($"تكلفة التصنيع للمنتج {finalProduct.Code} - {finalProduct.Name} غير محددة. راجع مكونات التكلفة قبل التحويل.");

                                var fromStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.FromWarehouseId &&
                                        ws.FinalProductId == finalProductId);

                                if (fromStock == null || fromStock.Quantity < item.Quantity)
                                    return BadRequest($"⚠️ الرصيد غير كاف للمنتج \"{finalProduct.Name}\". المتاح في مستودع التحويل: {fromStock?.Quantity ?? 0}, والمطلوب: {item.Quantity}.");

                                fromStock.Quantity -= item.Quantity;
                            }
                            else
                            {
                                var productId = item.ProductId!.Value;
                                var product = await _context.Products
                                    .AsNoTracking()
                                    .FirstOrDefaultAsync(p => p.Id == productId);

                                if (product == null)
                                    return BadRequest($"❌ الصنف غير موجود. ProductId = {productId}");

                                item.FinalProductId = null;
                                item.Unit = string.IsNullOrWhiteSpace(item.Unit) ? product.Unit : item.Unit;
                                item.ItemName = string.IsNullOrWhiteSpace(item.ItemName) ? product.Name : item.ItemName.Trim();
                                item.ItemCode = string.IsNullOrWhiteSpace(item.ItemCode) ? product.Code : item.ItemCode.Trim();

                                var fromStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.FromWarehouseId &&
                                        ws.ProductId == productId &&
                                        (ws.FinalProductId == null || ws.FinalProductId == 0));

                                if (fromStock == null || fromStock.Quantity < item.Quantity)
                                    return BadRequest($"⚠️ الكمية المتاحة من {product.Name} = {fromStock?.Quantity ?? 0} أقل من المطلوبة = {item.Quantity}.");

                                await fifo.PriceTransferAsync(item, dto.FromWarehouseId, dto.TransferDate);
                                fromStock.Quantity -= item.Quantity;
                            }
                        }

                        _context.StockTransfers.Add(dto);
                        await _context.SaveChangesAsync();

                        foreach (var item in dto.Items)
                        {
                            bool isFinal = IsFinalProductItem(item);

                            if (isFinal)
                            {
                                var finalProductId = item.FinalProductId!.Value;
                                var toStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.ToWarehouseId &&
                                        ws.FinalProductId == finalProductId);

                                if (toStock == null)
                                {
                                    _context.WarehouseStocks.Add(new WarehouseStock
                                    {
                                        WarehouseId = dto.ToWarehouseId,
                                        ItemType = "FinalProduct",
                                        FinalProductId = finalProductId,
                                        ProductId = null,
                                        Quantity = item.Quantity
                                    });
                                }
                                else
                                {
                                    toStock.Quantity += item.Quantity;
                                }
                            }
                            else
                            {
                                var productId = item.ProductId!.Value;
                                var toStock = await _context.WarehouseStocks
                                    .FirstOrDefaultAsync(ws =>
                                        ws.WarehouseId == dto.ToWarehouseId &&
                                        ws.ProductId == productId &&
                                        (ws.FinalProductId == null || ws.FinalProductId == 0));

                                if (toStock == null)
                                {
                                    _context.WarehouseStocks.Add(new WarehouseStock
                                    {
                                        WarehouseId = dto.ToWarehouseId,
                                        ItemType = "Product",
                                        ProductId = productId,
                                        FinalProductId = null,
                                        Quantity = item.Quantity
                                    });
                                }
                                else
                                {
                                    toStock.Quantity += item.Quantity;
                                }
                            }
                        }

                        await _context.SaveChangesAsync();
                        await fifo.RebuildAsync(dto.Items.Where(x => x.ProductId.HasValue && !IsFinalProductItem(x)).Select(x => x.ProductId!.Value), true);
                        await tx.CommitAsync();

                        var created = await BuildTransferResponse(dto.Id);
                        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, created);
                    }
                    catch
                    {
                        await tx.RollbackAsync();
                        throw;
                    }
                });
            }
            catch (Exception ex)
            {
                var message = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(ex is WarehouseFifoException ? 400 : 500, $"❌ خطأ داخلي: {message}");
            }
        }

        // Explicit maintenance operation: never write accounting data during GET/printing.
        // Only the vouchers reported by the user are eligible.
        [HttpPost("repair-missing-prices")]
        public async Task<IActionResult> RepairMissingPrices([FromQuery] bool dryRun = true, [FromQuery] bool allowCurrentProductPrice = false)
        {
            if (!CanEditTransfers) return Forbid();
            var voucherIds = new[] { 19, 23, 31, 32, 52, 55, 57, 60 };
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable);
                var transfers = await _context.StockTransfers.AsNoTracking()
                    .Include(t => t.Items).ThenInclude(i => i.Product)
                    .Where(t => voucherIds.Contains(t.Id))
                    .OrderBy(t => t.Id).ToListAsync();
                var rows = new List<PriceRepairRow>();
                foreach (var transfer in transfers)
                {
                    foreach (var item in transfer.Items.Where(i => i.Price <= 0))
                    {
                        var row = new PriceRepairRow
                        {
                            VoucherId = transfer.Id,
                            ItemId = item.Id,
                            ItemCode = GetItemCode(item),
                            Unit = item.Unit,
                            Quantity = item.Quantity,
                            OldPrice = item.Price,
                            OldTotal = item.Price * item.Quantity
                        };
                        rows.Add(row);
                        if (item.Price < 0 || item.Quantity <= 0)
                        {
                            row.Reason = "قيمة سالبة أو كمية غير صالحة؛ يلزم التحقق من المصدر.";
                            continue;
                        }
                        if (IsFinalProductItem(item) || !item.ProductId.HasValue)
                        {
                            row.Reason = "لا يوجد سجل تكلفة تصنيع تاريخي ضمن الملفات المتاحة؛ لم يستخدم سعر المنتج الحالي.";
                            continue;
                        }
                        var source = await ResolveTransferPrice(item, transfer.FromWarehouseId,
                            transfer.TransferDate, allowCurrentProductPrice);
                        row.SourceDetails = source;
                        row.Reason = source.Reason;
                        if (!source.Price.HasValue || source.Price.Value <= 0) continue;
                        var price = Math.Round(source.Price.Value, 2, MidpointRounding.AwayFromZero);
                        if (price <= 0)
                        {
                            row.Reason = "السعر يصبح صفراً بدقة التخزين decimal(18,2).";
                            continue;
                        }
                        row.NewPrice = price;
                        row.NewTotal = price * item.Quantity;
                        row.SourcePurchaseItemId = source.Source == "HistoricalPurchaseItem" ? source.SourceId : null;
                        row.SourceInvoiceDate = source.Source == "HistoricalPurchaseItem" ? source.SourceDate : null;
                        row.Status = "ready";
                        if (!dryRun)
                        {
                            // Atomic price-only update; no stock movements, deletion or renumbering.
                            var changed = await _context.StockTransferItems
                                .Where(i => i.Id == item.Id && i.StockTransferId == transfer.Id && i.Price == 0)
                                .ExecuteUpdateAsync(s => s.SetProperty(i => i.Price, price));
                            if (changed != 1)
                                throw new InvalidOperationException("تغير البند أثناء الإصلاح؛ أعد المعاينة.");
                            row.Status = "updated";
                        }
                    }
                }
                await tx.CommitAsync();
                var missingVoucherIds = voucherIds.Except(transfers.Select(t => t.Id)).ToArray();
                return Ok(new
                {
                    success = true,
                    dryRun,
                    allowCurrentProductPrice,
                    repairVersion = "3-receipt-cost-unit-aliases",
                    complete = missingVoucherIds.Length == 0 && rows.All(r => r.Status != "unresolved"),
                    voucherIds,
                    missingVoucherIds,
                    updatedCount = rows.Count(r => r.Status == "updated"),
                    readyCount = rows.Count(r => r.Status == "ready"),
                    unresolvedCount = rows.Count(r => r.Status == "unresolved"),
                    preservedPricedItems = transfers.Sum(t => t.Items.Count(i => i.Price > 0)),
                    performedBy = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.Identity?.Name,
                    performedAtUtc = DateTime.UtcNow,
                    pricingBasis = "Linked receipt; agreeing historical receipt costs in source warehouse; historical purchase fallback. Current product price only by explicit opt-in. Not FIFO or weighted average.",
                    rows
                });
            });
        }

        private sealed class TransferPriceSource
        {
            public decimal? Price { get; set; }
            public string Source { get; set; } = "None";
            public int? SourceId { get; set; }
            public int[] StockInItemIds { get; set; } = Array.Empty<int>();
            public DateTime? SourceDate { get; set; }
            public decimal? CurrentProductPrice { get; set; }
            public int HistoricalReceiptCount { get; set; }
            public int LaterReceiptCount { get; set; }
            public int LaterPurchaseCount { get; set; }
            public string Reason { get; set; } = "";
        }

        private static string NormalizePriceUnit(string? unit)
        {
            var value = (unit ?? "").Trim().ToLowerInvariant();
            return value switch
            {
                "piece" or "pieces" or "pc" or "pcs" or "حبة" or "حبه" or "قطعة" or "قطعه" => "piece",
                "meter" or "meters" or "metre" or "metres" or "m" or "متر" => "meter",
                "board" or "boards" or "sheet" or "sheets" or "لوح" => "board",
                "kg" or "kilogram" or "kilograms" or "كيلو" or "كيلوجرام" or "كجم" => "kg",
                _ => value
            };
        }

        private static bool SamePriceUnit(string? a, string? b) =>
            NormalizePriceUnit(a).Length > 0 && NormalizePriceUnit(a) == NormalizePriceUnit(b);

        private async Task<TransferPriceSource> ResolveTransferPrice(
            StockTransferItem item, int warehouseId, DateTime date, bool allowCurrentProductPrice)
        {
            var result = new TransferPriceSource();
            if (IsFinalProductItem(item) || !item.ProductId.HasValue || date == default)
            {
                result.Reason = "يلزم مصدر تكلفة تاريخي صالح لهذا البند.";
                return result;
            }
            var productId = item.ProductId.Value;
            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
            if (product != null && SamePriceUnit(item.Unit, product.Unit) && product.Price > 0)
                result.CurrentProductPrice = product.Price;
            var nextDay = date.Date.AddDays(1);
            var receipts = await _context.StockInVoucherItems.AsNoTracking()
                .Where(s => s.ProductId == productId && (s.FinalProductId == null || s.FinalProductId == 0)
                    && s.WarehouseId == warehouseId && s.StockInVoucher != null && s.Quantity > 0)
                .Select(s => new {
                    s.Id,
                    s.StockInVoucherId,
                    s.Unit,
                    s.ColorCode,
                    s.Price,
                    Date = s.StockInVoucher!.TransferDate
                })
                .ToListAsync();
            var compatible = receipts.Where(s => SamePriceUnit(s.Unit, item.Unit)
                && (string.IsNullOrWhiteSpace(s.ColorCode) || string.IsNullOrWhiteSpace(item.ColorCode)
                    || string.Equals(s.ColorCode.Trim(), item.ColorCode.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
            var historical = compatible.Where(s => s.Date < nextDay).ToList();
            result.HistoricalReceiptCount = historical.Count;
            result.LaterReceiptCount = compatible.Count(s => s.Date >= nextDay && s.Price > 0);
            var purchases = await _context.PurchaseInvoiceItems.AsNoTracking()
                .Where(p => p.ProductId == productId && p.Price > 0 && p.PurchaseInvoice != null)
                .Select(p => new { p.Id, p.Unit, p.Price, Date = p.PurchaseInvoice!.InvoiceDate })
                .ToListAsync();
            var matchingPurchases = purchases.Where(p => SamePriceUnit(p.Unit, item.Unit)).ToList();
            result.LaterPurchaseCount = matchingPurchases.Count(p => p.Date >= nextDay);

            // A specific receipt link takes precedence; never bypass a conflicting linked source.
            if (item.StockInVoucherId.GetValueOrDefault() > 0)
            {
                var linked = historical.Where(s => s.StockInVoucherId == item.StockInVoucherId).ToList();
                if (linked.Count == 0 || linked.Any(s => s.Price <= 0) || linked.Select(s => s.Price).Distinct().Count() != 1)
                {
                    result.Reason = "سند الإدخال المرتبط لا يطابق التاريخ/الوحدة/المستودع/اللون، أو يحتوي أسعاراً صفرية أو دفعات مختلفة؛ لم يتم تخمين تكلفة الدفعة.";
                    return result;
                }
                result.Price = linked[0].Price;
                result.Source = "LinkedStockInVoucher";
                result.SourceId = linked[0].StockInVoucherId;
                result.SourceDate = linked[0].Date;
                result.StockInItemIds = linked.Select(s => s.Id).ToArray();
                result.Reason = "سعر محفوظ في سند الإدخال المرتبط؛ كل البنود المطابقة لها نفس السعر.";
                return result;
            }

            // Without a batch link, use receipt cost only when all historical positive
            // prices agree. Never guess FIFO or invent a weighted average.
            var pricedReceipts = historical.Where(s => s.Price > 0).ToList();
            if (pricedReceipts.Count > 0)
            {
                if (pricedReceipts.Select(s => s.Price).Distinct().Count() != 1)
                {
                    result.Reason = "سندات الإدخال تحتوي أسعار دفعات مختلفة لنفس الصنف؛ يلزم تحديد الدفعة، ولم يتم اختيار سعر عشوائي.";
                    return result;
                }
                var receipt = pricedReceipts.OrderByDescending(s => s.Date).ThenByDescending(s => s.Id).First();
                result.Price = receipt.Price;
                result.Source = "UnambiguousHistoricalStockInCost";
                result.SourceId = receipt.StockInVoucherId;
                result.SourceDate = receipt.Date;
                result.StockInItemIds = pricedReceipts.Select(s => s.Id).ToArray();
                result.Reason = "أسعار الإدخال التاريخية الموجبة متفقة للصنف في مستودع المصدر وبنفس الوحدة؛ المصدر هو سعر الإدخال.";
                return result;
            }
            var purchase = matchingPurchases.Where(p => p.Date < nextDay)
                .OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).FirstOrDefault();
            if (purchase != null)
            {
                result.Price = purchase.Price;
                result.Source = "HistoricalPurchaseItem";
                result.SourceId = purchase.Id;
                result.SourceDate = purchase.Date;
                result.Reason = "لا يوجد سعر إدخال مطابق؛ استخدم آخر سعر شراء موجب بنفس الوحدة حتى يوم السند.";
                return result;
            }

            if (allowCurrentProductPrice && result.CurrentProductPrice > 0)
            {
                result.Price = result.CurrentProductPrice;
                result.Source = "CurrentProductPriceExplicitFallback";
                result.SourceId = productId;
                result.Reason = "استخدام سعر بطاقة الصنف الحالي باختيار صريح؛ هذا السعر غير مثبت كتاريخي.";
                return result;
            }
            result.Reason = result.CurrentProductPrice > 0
                ? "لا يوجد مصدر تاريخي مطابق. سعر البطاقة الحالي متاح في currentProductPrice؛ لا يستخدم إلا مع allowCurrentProductPrice=true."
                : "لا يوجد سعر تاريخي مطابق أو سعر بطاقة موجب. راجع أعداد المصادر اللاحقة؛ يلزم مستند تكلفة إضافي.";
            return result;
        }

        private sealed class PriceRepairRow
        {
            public int VoucherId { get; set; }
            public int ItemId { get; set; }
            public string ItemCode { get; set; } = "";
            public string Unit { get; set; } = "";
            public decimal Quantity { get; set; }
            public decimal OldPrice { get; set; }
            public decimal OldTotal { get; set; }
            public decimal? NewPrice { get; set; }
            public decimal? NewTotal { get; set; }
            public int? SourcePurchaseItemId { get; set; }
            public DateTime? SourceInvoiceDate { get; set; }
            public TransferPriceSource? SourceDetails { get; set; }
            public string Status { get; set; } = "unresolved";
            public string Reason { get; set; } = "";
        }

        private static object MapTransferDto(StockTransfer transfer, Dictionary<int, string> whNames)
        {
            return new
            {
                transfer.Id,
                transfer.MaterialIssueId,
                transfer.FromWarehouseId,
                FromWarehouseName = whNames.GetValueOrDefault(transfer.FromWarehouseId, ""),
                transfer.ToWarehouseId,
                ToWarehouseName = whNames.GetValueOrDefault(transfer.ToWarehouseId, ""),
                transfer.WarehouseKeeperName,
                transfer.WarehouseKeeperSignature,
                transfer.TransferDate,
                transfer.OperatingOrder,
                transfer.Notes,
                Items = (transfer.Items ?? new List<StockTransferItem>()).Select(i => new
                {
                    i.Id,
                    i.ItemType,
                    i.ProductId,
                    i.FinalProductId,
                    ProductName = GetItemName(i),
                    ProductCode = GetItemCode(i),
                    ItemName = GetItemName(i),
                    ItemCode = GetItemCode(i),
                    i.Unit,
                    i.Quantity,
                    i.Price,
                    TotalCost = i.TotalCost,
                    i.ColorCode
                })
            };
        }

        private async Task<object> BuildTransferResponse(int id)
        {
            var transfer = await _context.StockTransfers
                .AsNoTracking()
                .Include(t => t.Items).ThenInclude(i => i.Product)
                .Include(t => t.Items).ThenInclude(i => i.FinalProduct)
                .AsSplitQuery()
                .FirstAsync(t => t.Id == id);

            var whNames = await _context.Warehouses
                .AsNoTracking()
                .ToDictionaryAsync(w => w.Id, w => w.Name ?? "");

            return MapTransferDto(transfer, whNames);
        }

        private static bool IsFinalProductItem(StockTransferItem item)
        {
            return string.Equals(item.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                   || item.FinalProductId.GetValueOrDefault() > 0;
        }

        private static string GetItemName(StockTransferItem item)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemName))
                return item.ItemName;

            if (IsFinalProductItem(item))
                return item.FinalProduct?.Name ?? "";

            return item.Product?.Name ?? "";
        }

        private static string GetItemCode(StockTransferItem item)
        {
            if (!string.IsNullOrWhiteSpace(item.ItemCode))
                return item.ItemCode;

            if (IsFinalProductItem(item))
                return item.FinalProduct?.Code ?? "";

            return item.Product?.Code ?? "";
        }

        private static decimal CalculateFinalProductUnitCost(FinalProduct finalProduct)
        {
            var direct = finalProduct.Components?.Sum(c => Convert.ToDecimal(c.UnitCost)) ?? 0m;
            var industrialIndirect = finalProduct.IndirectCosts?
                .Where(c => IsIndustrialClassification(c.MainClassification) || IsIndustrialClassification(c.AccountName))
                .Sum(c => Convert.ToDecimal(c.UnitCost)) ?? 0m;

            return Math.Round(direct + industrialIndirect, 2);
        }

        private static bool IsIndustrialClassification(string? value)
        {
            var v = (value ?? "").Trim();
            return v.Contains("تكلفة الرواتب")
                   || v.Contains("الأجور الأنتاجية")
                   || v.Contains("الاجور انتاجي")
                   || v.Contains("المصاريف التشغيلية الإضافية");
        }
    }
}
