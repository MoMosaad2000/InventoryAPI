using InventoryAPI.Services;
using System;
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
    [ApiController]
    [Route("api/[controller]")]
    public class StockOutVoucherController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        public StockOutVoucherController(InventoryDbContext context) => _context = context;

        private bool CanManageVoucherEdits()
        {
            return User.Claims
                .Where(c => string.Equals(c.Type, "Permissions", StringComparison.OrdinalIgnoreCase))
                .SelectMany(c => c.Value.Split(',',
                    StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Any(permission =>
                    string.Equals(permission, "*", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(permission, "Accounts.Manage", StringComparison.OrdinalIgnoreCase));
        }

        [HttpGet("next-id")]
        public async Task<ActionResult<int>> GetNextId()
        {
            var max = await _context.StockOutVouchers.MaxAsync(v => (int?)v.Id) ?? 0;
            return Ok(max + 1);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var vouchers = await _context.StockOutVouchers
                .AsNoTracking()
                .Include(v => v.Customer)
                .Include(v => v.Supplier)
                .Include(v => v.ToWarehouse)
                .Include(v => v.Items).ThenInclude(i => i.Product)
                .Include(v => v.Items).ThenInclude(i => i.FinalProduct)
                .Include(v => v.Items).ThenInclude(i => i.Warehouse)
                .Include(v => v.Items).ThenInclude(i => i.Customer)
                .Include(v => v.Items).ThenInclude(i => i.Supplier)
                .ToListAsync();

            return Ok(new
            {
                success = true,
                data = vouchers.Select(v => ToResponse(v))
            });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var voucher = await _context.StockOutVouchers
                .AsNoTracking()
                .Include(v => v.Customer)
                .Include(v => v.Supplier)
                .Include(v => v.ToWarehouse)
                .Include(v => v.Items).ThenInclude(i => i.Product)
                .Include(v => v.Items).ThenInclude(i => i.FinalProduct)
                .Include(v => v.Items).ThenInclude(i => i.Warehouse)
                .Include(v => v.Items).ThenInclude(i => i.Customer)
                .Include(v => v.Items).ThenInclude(i => i.Supplier)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (voucher == null)
                return NotFound(new { success = false, data = "❌ السند غير موجود." });

            return Ok(new { success = true, data = ToResponse(voucher) });
        }

        // PUT /api/StockOutVoucher/{id}
        // تعديل حقيقي وآمن لسند الصرف نفسه (وليس StockTransfer).
        // Accounts.Manage أو * فقط. يتم عكس أثر السند القديم، إعادة بناء FIFO،
        // ثم تطبيق السند الجديد داخل Transaction واحدة.
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] StockOutVoucher dto)
        {
            if (!CanManageVoucherEdits())
                return Forbid();

            if (dto == null || id <= 0 || dto.Items == null || !dto.Items.Any())
                return BadRequest(new { success = false, data = "⚠️ بيانات سند الصرف غير صالحة." });

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var fifo = new WarehouseTransferFifoService(_context);

                try
                {
                    var voucher = await _context.StockOutVouchers
                        .Include(v => v.Items)
                        .FirstOrDefaultAsync(v => v.Id == id);

                    if (voucher == null)
                        return NotFound(new { success = false, data = "❌ سند الصرف غير موجود." });

                    var affectedProducts = voucher.Items.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue)
                        .Select(x => x.ProductId!.Value).Concat(dto.Items.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue).Select(x => x.ProductId!.Value)).Distinct().ToList();
                    await fifo.EnsureBaselineAsync(affectedProducts);
                    // 1) عكس أثر السند القديم على WarehouseStocks.
                    foreach (var oldItem in voucher.Items)
                    {
                        bool isFinal =
                            string.Equals(oldItem.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) ||
                            oldItem.FinalProductId.HasValue;

                        WarehouseStock? stock;
                        if (isFinal)
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == oldItem.WarehouseId &&
                                s.FinalProductId == oldItem.FinalProductId);
                        }
                        else
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == oldItem.WarehouseId &&
                                s.ProductId == oldItem.ProductId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));
                        }

                        if (stock == null)
                        {
                            _context.WarehouseStocks.Add(new WarehouseStock
                            {
                                WarehouseId = oldItem.WarehouseId,
                                ItemType = isFinal ? "FinalProduct" : "Product",
                                ProductId = isFinal ? null : oldItem.ProductId,
                                FinalProductId = isFinal ? oldItem.FinalProductId : null,
                                Quantity = oldItem.Quantity
                            });
                        }
                        else
                        {
                            stock.Quantity += oldItem.Quantity;
                        }
                    }

                    _context.StockOutVoucherItems.RemoveRange(voucher.Items);
                    voucher.Items.Clear();
                    await _context.SaveChangesAsync();

                    // 2) إعادة بناء RemainingQuantity لكل Lots مع استبعاد السند الجاري
                    // حتى نلغي أثر FIFO القديم قبل استهلاك البنود الجديدة.
                    await RebuildRemainingQuantitiesAsync(excludeStockOutVoucherId: id);
                    await fifo.RebuildAsync(affectedProducts);

                    // 3) تحقق من جهة الصرف الجديدة.
                    var destinationType = string.Equals(dto.DestinationType, "Supplier", StringComparison.OrdinalIgnoreCase)
                        ? "Supplier"
                        : "Customer";

                    int? headerCustomerId = null;
                    int? headerSupplierId = null;

                    if (destinationType == "Customer")
                    {
                        headerCustomerId = dto.CustomerId.GetValueOrDefault() > 0
                            ? dto.CustomerId.Value
                            : dto.Items.Select(x => x.CustomerId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                        if (!headerCustomerId.HasValue || headerCustomerId.Value <= 0)
                            return BadRequest(new { success = false, data = "⚠️ يجب اختيار المشتري." });

                        if (!await _context.Customers.AnyAsync(c => c.Id == headerCustomerId.Value))
                            return BadRequest(new { success = false, data = "❌ المشتري غير موجود." });
                    }
                    else
                    {
                        headerSupplierId = dto.SupplierId.GetValueOrDefault() > 0
                            ? dto.SupplierId.Value
                            : dto.Items.Select(x => x.SupplierId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                        if (!headerSupplierId.HasValue || headerSupplierId.Value <= 0)
                            return BadRequest(new { success = false, data = "⚠️ يجب اختيار المورد." });

                        if (!await _context.Suppliers.AnyAsync(s => s.Id == headerSupplierId.Value))
                            return BadRequest(new { success = false, data = "❌ المورد غير موجود." });
                    }

                    voucher.TransferDate = dto.TransferDate == default ? voucher.TransferDate : dto.TransferDate;
                    voucher.DestinationType = destinationType;
                    voucher.CustomerId = destinationType == "Customer" ? headerCustomerId : null;
                    voucher.SupplierId = destinationType == "Supplier" ? headerSupplierId : null;
                    voucher.ToWarehouseId = null;
                    voucher.WarehouseKeeperName = CleanText(dto.WarehouseKeeperName, 100);
                    if (!string.IsNullOrWhiteSpace(dto.WarehouseKeeperSignature))
                        voucher.WarehouseKeeperSignature = dto.WarehouseKeeperSignature;
                    voucher.OperatingOrder = CleanText(dto.OperatingOrder, 100);
                    voucher.Notes = CleanText(dto.Notes, 500);

                    // 4) بناء البنود الجديدة وتطبيق الصرف الحقيقي.
                    foreach (var input in dto.Items)
                    {
                        var itemType = string.Equals(input.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                            ? "FinalProduct"
                            : "Product";

                        if (input.WarehouseId <= 0)
                            return BadRequest(new { success = false, data = "⚠️ المستودع المصروف منه غير محدد." });

                        if (input.Quantity <= 0)
                            return BadRequest(new { success = false, data = "⚠️ الكمية يجب أن تكون أكبر من صفر." });

                        StockOutVoucherItem item;

                        if (itemType == "FinalProduct")
                        {
                            var finalProductId = input.FinalProductId.GetValueOrDefault();
                            if (finalProductId <= 0)
                                return BadRequest(new { success = false, data = "⚠️ المنتج التام غير محدد." });

                            var finalProduct = await _context.FinalProducts
                                .Include(p => p.Components)
                                .Include(p => p.IndirectCosts)
                                .FirstOrDefaultAsync(p => p.Id == finalProductId);

                            if (finalProduct == null)
                                return BadRequest(new { success = false, data = "❌ المنتج التام غير موجود." });

                            var stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == input.WarehouseId &&
                                s.FinalProductId == finalProductId);

                            if (stock == null || stock.Quantity < input.Quantity)
                                return BadRequest(new
                                {
                                    success = false,
                                    data = $"الرصيد غير كاف للمنتج \"{finalProduct.Name}\". المتاح: {stock?.Quantity ?? 0}, المطلوب: {input.Quantity}."
                                });

                            var lots = await _context.StockInVoucherItems
                                .Include(x => x.StockInVoucher)
                                .Where(x =>
                                    x.ItemType == "FinalProduct" &&
                                    x.FinalProductId == finalProductId &&
                                    x.WarehouseId == input.WarehouseId &&
                                    x.RemainingQuantity > 0)
                                .OrderBy(x => x.StockInVoucher!.TransferDate)
                                .ThenBy(x => x.Id)
                                .ToListAsync();

                            decimal totalCost;
                            decimal unitPrice;

                            if (lots.Sum(x => Convert.ToDecimal(x.RemainingQuantity)) >= input.Quantity)
                            {
                                totalCost = ConsumeLots(lots, input.Quantity);
                                unitPrice = input.Quantity > 0 ? totalCost / input.Quantity : 0;
                            }
                            else
                            {
                                unitPrice = CalculateFinalProductIndustrialCost(finalProduct);
                                totalCost = Math.Round(unitPrice * input.Quantity, 2);
                            }

                            stock.Quantity -= input.Quantity;
                            if (stock.Quantity < 0) stock.Quantity = 0;

                            item = new StockOutVoucherItem
                            {
                                ItemType = "FinalProduct",
                                ProductId = null,
                                FinalProductId = finalProductId,
                                ProductCode = finalProduct.Code ?? input.ProductCode ?? "",
                                ProductName = finalProduct.Name ?? input.ProductName ?? "",
                                Unit = finalProduct.Unit ?? input.Unit ?? "حبة",
                                WarehouseId = input.WarehouseId,
                                CustomerId = destinationType == "Customer" ? headerCustomerId : null,
                                SupplierId = destinationType == "Supplier" ? headerSupplierId : null,
                                Quantity = input.Quantity,
                                Price = Math.Round(unitPrice, 2),
                                TotalCost = Math.Round(totalCost, 2),
                                ColorCode = input.ColorCode ?? ""
                            };
                        }
                        else
                        {
                            var productId = input.ProductId.GetValueOrDefault();
                            if (productId <= 0)
                                return BadRequest(new { success = false, data = "⚠️ الصنف غير محدد." });

                            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
                            if (product == null)
                                return BadRequest(new { success = false, data = "❌ الصنف غير موجود." });

                            var stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == input.WarehouseId &&
                                s.ProductId == productId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));

                            if (stock == null || stock.Quantity < input.Quantity)
                                return BadRequest(new
                                {
                                    success = false,
                                    data = $"الرصيد غير كاف للصنف \"{product.Name}\". المتاح: {stock?.Quantity ?? 0}, المطلوب: {input.Quantity}."
                                });

                            var allocation = await fifo.TryConsumeOutAsync(productId, input.WarehouseId, voucher.TransferDate, input.Quantity);
                            var totalCost = Math.Round(allocation.Sum(x => x.Quantity * x.Price), 2);
                            var unitPrice = totalCost / input.Quantity;

                            stock.Quantity -= input.Quantity;
                            if (stock.Quantity < 0) stock.Quantity = 0;

                            item = new StockOutVoucherItem
                            {
                                ItemType = "Product",
                                FifoAllocationsJson = WarehouseFifoLedger.Serialize(allocation),
                                ProductId = productId,
                                FinalProductId = null,
                                ProductCode = product.Code ?? input.ProductCode ?? "",
                                ProductName = product.Name ?? input.ProductName ?? "",
                                Unit = product.Unit ?? input.Unit ?? "حبة",
                                WarehouseId = input.WarehouseId,
                                CustomerId = destinationType == "Customer" ? headerCustomerId : null,
                                SupplierId = destinationType == "Supplier" ? headerSupplierId : null,
                                Quantity = input.Quantity,
                                Price = Math.Round(unitPrice, 2),
                                TotalCost = Math.Round(totalCost, 2),
                                ColorCode = input.ColorCode ?? ""
                            };
                        }

                        voucher.Items.Add(item);
                    }

                    await _context.SaveChangesAsync();
                    await fifo.RebuildAsync(affectedProducts);
                    await tx.CommitAsync();

                    // إعادة قراءة السند بعلاقاته للرد.
                    var updated = await _context.StockOutVouchers
                        .AsNoTracking()
                        .Include(v => v.Customer)
                        .Include(v => v.Supplier)
                        .Include(v => v.ToWarehouse)
                        .Include(v => v.Items).ThenInclude(i => i.Product)
                        .Include(v => v.Items).ThenInclude(i => i.FinalProduct)
                        .Include(v => v.Items).ThenInclude(i => i.Warehouse)
                        .Include(v => v.Items).ThenInclude(i => i.Customer)
                        .Include(v => v.Items).ThenInclude(i => i.Supplier)
                        .FirstAsync(v => v.Id == id);

                    return Ok(new
                    {
                        success = true,
                        message = "✅ تم تعديل سند الصرف وتحديث الرصيد وFIFO بنجاح.",
                        data = ToResponse(updated)
                    });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new
                    {
                        success = false,
                        data = $"❌ خطأ أثناء تعديل سند الصرف: {ex.InnerException?.Message ?? ex.Message}"
                    });
                }
            });
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] StockOutVoucher dto)
        {
            if (dto == null || dto.Items == null || !dto.Items.Any())
                return BadRequest(new { success = false, data = "⚠️ بيانات السند غير مكتملة." });

            var destinationType = string.Equals(dto.DestinationType, "Supplier", StringComparison.OrdinalIgnoreCase)
                ? "Supplier"
                : "Customer";

            int? headerCustomerId = null;
            int? headerSupplierId = null;

            if (destinationType == "Customer")
            {
                headerCustomerId = dto.CustomerId.GetValueOrDefault() > 0
                    ? dto.CustomerId.Value
                    : dto.Items.Select(x => x.CustomerId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                if (!headerCustomerId.HasValue || headerCustomerId.Value <= 0)
                    return BadRequest(new { success = false, data = "⚠️ يجب اختيار المشتري." });

                var customerExists = await _context.Customers.AnyAsync(c => c.Id == headerCustomerId.Value);
                if (!customerExists)
                    return BadRequest(new { success = false, data = "❌ المشتري غير موجود." });
            }
            else
            {
                headerSupplierId = dto.SupplierId.GetValueOrDefault() > 0
                    ? dto.SupplierId.Value
                    : dto.Items.Select(x => x.SupplierId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                if (!headerSupplierId.HasValue || headerSupplierId.Value <= 0)
                    return BadRequest(new { success = false, data = "⚠️ يجب اختيار المورد." });

                var supplierExists = await _context.Suppliers.AnyAsync(s => s.Id == headerSupplierId.Value);
                if (!supplierExists)
                    return BadRequest(new { success = false, data = "❌ المورد غير موجود." });
            }

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                    var maxId = await _context.StockOutVouchers.MaxAsync(v => (int?)v.Id) ?? 0;
                    var nextId = maxId + 1;
                    await _context.Database.ExecuteSqlRawAsync($"ALTER TABLE stockoutvouchers AUTO_INCREMENT = {nextId};");

                await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var fifo = new WarehouseTransferFifoService(_context);

                try
                {

                    var entity = new StockOutVoucher
                    {
                        TransferDate = dto.TransferDate == default ? DateTime.UtcNow : dto.TransferDate,
                        DestinationType = destinationType,
                        CustomerId = destinationType == "Customer" ? headerCustomerId : null,
                        SupplierId = destinationType == "Supplier" ? headerSupplierId : null,
                        ToWarehouseId = null,
                        WarehouseKeeperName = CleanText(dto.WarehouseKeeperName, 100),
                        WarehouseKeeperSignature = dto.WarehouseKeeperSignature,
                        OperatingOrder = CleanText(dto.OperatingOrder, 100),
                        Notes = CleanText(dto.Notes, 500),
                        Items = new()
                    };

                    foreach (var input in dto.Items)
                    {
                        var itemType = string.Equals(input.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                            ? "FinalProduct"
                            : "Product";

                        if (input.WarehouseId <= 0)
                            return BadRequest(new { success = false, data = "⚠️ المستودع المصروف منه غير محدد." });

                        if (input.Quantity <= 0)
                            return BadRequest(new { success = false, data = "⚠️ الكمية يجب أن تكون أكبر من صفر." });

                        StockOutVoucherItem item;
                        if (itemType == "FinalProduct")
                        {
                            var finalProductId = input.FinalProductId.GetValueOrDefault();
                            if (finalProductId <= 0)
                                return BadRequest(new { success = false, data = "⚠️ المنتج التام غير محدد." });

                            var finalProduct = await _context.FinalProducts
                                .Include(p => p.Components)
                                .Include(p => p.IndirectCosts)
                                .FirstOrDefaultAsync(p => p.Id == finalProductId);

                            if (finalProduct == null)
                                return BadRequest(new { success = false, data = "❌ المنتج التام غير موجود." });

                            var stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == input.WarehouseId &&
                                s.FinalProductId == finalProductId);

                            if (stock == null || stock.Quantity < input.Quantity)
                                return BadRequest(new
                                {
                                    success = false,
                                    data = $"الرصيد غير كاف للمنتج \"{finalProduct.Name}\". المتاح في مستودع الصرف: {stock?.Quantity ?? 0}, والمطلوب: {input.Quantity}."
                                });

                            decimal unitPrice;
                            decimal totalCost;
                            var lots = await _context.StockInVoucherItems
                                .Include(x => x.StockInVoucher)
                                .Where(x =>
                                    x.ItemType == "FinalProduct" &&
                                    x.FinalProductId == finalProductId &&
                                    x.WarehouseId == input.WarehouseId &&
                                    x.RemainingQuantity > 0)
                                .OrderBy(x => x.StockInVoucher!.TransferDate)
                                .ThenBy(x => x.Id)
                                .ToListAsync();

                            if (lots.Sum(x => Convert.ToDecimal(x.RemainingQuantity)) >= input.Quantity)
                            {
                                totalCost = ConsumeLots(lots, input.Quantity);
                                unitPrice = input.Quantity > 0 ? totalCost / input.Quantity : 0;
                            }
                            else
                            {
                                unitPrice = CalculateFinalProductIndustrialCost(finalProduct);
                                totalCost = Math.Round(unitPrice * input.Quantity, 2);
                            }

                            stock.ItemType = "FinalProduct";
                            stock.ProductId = null;
                            stock.FinalProductId = finalProductId;
                            stock.Quantity -= input.Quantity;
                            if (stock.Quantity < 0) stock.Quantity = 0;

                            item = new StockOutVoucherItem
                            {
                                ItemType = "FinalProduct",
                                ProductId = null,
                                FinalProductId = finalProductId,
                                ProductCode = finalProduct.Code ?? input.ProductCode ?? "",
                                ProductName = finalProduct.Name ?? input.ProductName ?? "",
                                Unit = finalProduct.Unit ?? input.Unit ?? "حبة",
                                WarehouseId = input.WarehouseId,
                                CustomerId = destinationType == "Customer" ? headerCustomerId : null,
                                SupplierId = destinationType == "Supplier" ? headerSupplierId : null,
                                Quantity = input.Quantity,
                                Price = Math.Round(unitPrice, 2),
                                TotalCost = Math.Round(totalCost, 2),
                                ColorCode = input.ColorCode ?? ""
                            };
                        }
                        else
                        {
                            var productId = input.ProductId.GetValueOrDefault();
                            if (productId <= 0)
                                return BadRequest(new { success = false, data = "⚠️ الصنف غير محدد." });

                            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
                            if (product == null)
                                return BadRequest(new { success = false, data = "❌ الصنف غير موجود." });

                            var stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == input.WarehouseId &&
                                s.ProductId == productId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));

                            if (stock == null || stock.Quantity < input.Quantity)
                                return BadRequest(new
                                {
                                    success = false,
                                    data = $"الرصيد غير كاف للصنف \"{product.Name}\". المتاح في مستودع الصرف: {stock?.Quantity ?? 0}, والمطلوب: {input.Quantity}."
                                });

                            var allocation = await fifo.TryConsumeOutAsync(productId, input.WarehouseId, entity.TransferDate, input.Quantity);
                            var totalCost = Math.Round(allocation.Sum(x => x.Quantity * x.Price), 2);
                            var unitPrice = totalCost / input.Quantity;

                            stock.ItemType = "Product";
                            stock.ProductId = productId;
                            stock.FinalProductId = null;
                            stock.Quantity -= input.Quantity;
                            if (stock.Quantity < 0) stock.Quantity = 0;

                            item = new StockOutVoucherItem
                            {
                                ItemType = "Product",
                                FifoAllocationsJson = WarehouseFifoLedger.Serialize(allocation),
                                ProductId = productId,
                                FinalProductId = null,
                                ProductCode = product.Code ?? input.ProductCode ?? "",
                                ProductName = product.Name ?? input.ProductName ?? "",
                                Unit = product.Unit ?? input.Unit ?? "حبة",
                                WarehouseId = input.WarehouseId,
                                CustomerId = destinationType == "Customer" ? headerCustomerId : null,
                                SupplierId = destinationType == "Supplier" ? headerSupplierId : null,
                                Quantity = input.Quantity,
                                Price = Math.Round(unitPrice, 2),
                                TotalCost = Math.Round(totalCost, 2),
                                ColorCode = input.ColorCode ?? ""
                            };
                        }

                        entity.Items.Add(item);
                    }

                    _context.StockOutVouchers.Add(entity);
                    await _context.SaveChangesAsync();
                    await fifo.RebuildAsync(entity.Items.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue).Select(x => x.ProductId!.Value));
                    await tx.CommitAsync();

                    return CreatedAtAction(nameof(GetById), new { id = entity.Id }, new { success = true, data = ToResponse(entity) });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new { success = false, data = $"❌ خطأ داخلي: {ex.InnerException?.Message ?? ex.Message}" });
                }
            });
        }


        private async Task RebuildRemainingQuantitiesAsync(int? excludeStockOutVoucherId = null)
        {
            var lots = await _context.StockInVoucherItems
                .Where(x => x.FinalProductId.HasValue && x.FinalProductId > 0)
                .Include(x => x.StockInVoucher)
                .OrderBy(x => x.StockInVoucher!.TransferDate)
                .ThenBy(x => x.Id)
                .ToListAsync();

            foreach (var lot in lots)
                lot.RemainingQuantity = lot.Quantity;

            var outVouchers = await _context.StockOutVouchers
                .Include(v => v.Items)
                .Where(v => !excludeStockOutVoucherId.HasValue || v.Id != excludeStockOutVoucherId.Value)
                .OrderBy(v => v.TransferDate)
                .ThenBy(v => v.Id)
                .ToListAsync();

            foreach (var outVoucher in outVouchers)
            {
                foreach (var outItem in outVoucher.Items)
                {
                    bool isFinal =
                        string.Equals(outItem.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) ||
                        outItem.FinalProductId.HasValue;

                    if (!isFinal) continue;

                    var matchingLots = lots
                        .Where(l =>
                            l.WarehouseId == outItem.WarehouseId &&
                            l.RemainingQuantity > 0 &&
                            (isFinal
                                ? (string.Equals(l.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase) &&
                                   l.FinalProductId == outItem.FinalProductId)
                                : (l.ProductId == outItem.ProductId &&
                                   !l.FinalProductId.HasValue)))
                        .OrderBy(l => l.StockInVoucher!.TransferDate)
                        .ThenBy(l => l.Id)
                        .ToList();

                    decimal remaining = outItem.Quantity;

                    foreach (var lot in matchingLots)
                    {
                        if (remaining <= 0) break;

                        decimal available = lot.RemainingQuantity;
                        if (available <= 0) continue;

                        var take = Math.Min(available, remaining);
                        lot.RemainingQuantity = available - take;
                        remaining -= take;
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        private static string? CleanText(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var text = value.Trim().Replace("<", "").Replace(">", "");
            return text.Length <= maxLength ? text : text.Substring(0, maxLength);
        }

        private static decimal ConsumeLots(List<StockInVoucherItem> lots, decimal qty)
        {
            decimal remaining = qty;
            decimal total = 0m;

            foreach (var lot in lots)
            {
                if (remaining <= 0) break;
                var available = Convert.ToDecimal(lot.RemainingQuantity);
                if (available <= 0) continue;

                var take = Math.Min(available, remaining);
                total += take * lot.Price;
                lot.RemainingQuantity = available - take;
                remaining -= take;
            }

            return Math.Round(total, 2);
        }

        private static decimal CalculateFinalProductIndustrialCost(FinalProduct finalProduct)
        {
            decimal directMaterials = 0m;
            if (finalProduct.Components != null)
            {
                foreach (var c in finalProduct.Components)
                {
                    decimal unitCost = Convert.ToDecimal(c.UnitCost);
                    decimal qty = Convert.ToDecimal(c.Quantity);
                    decimal price = Convert.ToDecimal(c.Price);
                    directMaterials += unitCost > 0 ? unitCost : (qty * price);
                }
            }

            decimal industrialIndirect = 0m;
            if (finalProduct.IndirectCosts != null)
            {
                foreach (var c in finalProduct.IndirectCosts)
                {
                    if (IsIndustrialClassification(c.MainClassification) || IsIndustrialClassification(c.AccountName))
                    {
                        industrialIndirect += Convert.ToDecimal(c.UnitCost);
                    }
                }
            }

            return Math.Round(directMaterials + industrialIndirect, 2);
        }

        private static bool IsIndustrialClassification(string? value)
        {
            var text = (value ?? "").Trim();
            return text.Contains("تكلفة الرواتب")
                   || text.Contains("الأجور الأنتاجية")
                   || text.Contains("الاجور انتاجي")
                   || text.Contains("المصاريف التشغيلية الإضافية")
                   || text.Contains("المصاريف التشغيليه الاضافيه")
                   || text.Contains("تشغيلية")
                   || text.Contains("Production salaries")
                   || text.Contains("Extra operating");
        }

        private static object ToResponse(StockOutVoucher v)
        {
            var destinationName = string.Equals(v.DestinationType, "Supplier", StringComparison.OrdinalIgnoreCase)
                ? v.Supplier?.Name
                : v.Customer?.Name;

            return new
            {
                id = v.Id,
                transferDate = v.TransferDate,
                destinationType = v.DestinationType,
                customerId = v.CustomerId,
                customerName = v.Customer?.Name,
                supplierId = v.SupplierId,
                supplierName = v.Supplier?.Name,
                toWarehouseId = v.ToWarehouseId,
                toWarehouseName = v.ToWarehouse?.Name,
                destinationName,
                warehouseKeeper = v.WarehouseKeeperName,
                warehouseKeeperName = v.WarehouseKeeperName,
                warehouseKeeperSignature = v.WarehouseKeeperSignature,
                operatingOrder = v.OperatingOrder,
                notes = v.Notes,
                items = v.Items.Select(i => new
                {
                    id = i.Id,
                    itemType = i.ItemType,
                    productId = i.ProductId,
                    finalProductId = i.FinalProductId,
                    productCode = !string.IsNullOrWhiteSpace(i.ProductCode) ? i.ProductCode : (i.Product != null ? i.Product.Code : i.FinalProduct != null ? i.FinalProduct.Code : ""),
                    productName = !string.IsNullOrWhiteSpace(i.ProductName) ? i.ProductName : (i.Product != null ? i.Product.Name : i.FinalProduct != null ? i.FinalProduct.Name : ""),
                    unit = !string.IsNullOrWhiteSpace(i.Unit) ? i.Unit : (i.Product != null ? i.Product.Unit : i.FinalProduct != null ? i.FinalProduct.Unit : "حبة"),
                    quantity = i.Quantity,
                    warehouseId = i.WarehouseId,
                    fromWarehouse = i.Warehouse != null ? i.Warehouse.Name : "",
                    destinationType = v.DestinationType,
                    customerId = i.CustomerId ?? v.CustomerId,
                    customerName = i.Customer != null ? i.Customer.Name : v.Customer?.Name,
                    supplierId = i.SupplierId ?? v.SupplierId,
                    supplierName = i.Supplier != null ? i.Supplier.Name : v.Supplier?.Name,
                    toWarehouseName = v.ToWarehouse != null ? v.ToWarehouse.Name : null,
                    destinationName,
                    price = i.Price,
                    totalCost = i.TotalCost,
                    colorCode = i.ColorCode ?? ""
                })
            };
        }
    }
}