using InventoryAPI.Services;
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class StockInVoucherController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public StockInVoucherController(InventoryDbContext context)
        {
            _context = context;
        }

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

        public class StockInVoucherCreateDto
        {
            public int? SequenceNumber { get; set; }

            [Required]
            public DateTime TransferDate { get; set; }

            public string? SourceType { get; set; } = "Supplier";
            public int? FromWarehouseId { get; set; }
            public int? CustomerId { get; set; }

            public string? WarehouseKeeperName { get; set; }
            public string? WarehouseKeeperSignature { get; set; }
            public string? OperatingOrder { get; set; }
            public string? Notes { get; set; }

            [Required]
            public List<StockInVoucherItemCreateDto> Items { get; set; } = new();
        }

        public class StockInVoucherItemCreateDto
        {
            public int Id { get; set; } // Existing row identity on PUT; zero for new rows.
            public string? ItemType { get; set; } = "Product";

            public int? ProductId { get; set; }
            public int? FinalProductId { get; set; }

            public int? SupplierId { get; set; }
            public string? SupplierCode { get; set; }
            public string? SupplierName { get; set; }

            public int? CustomerId { get; set; }
            public string? CustomerCode { get; set; }
            public string? CustomerName { get; set; }

            [Required]
            public int WarehouseId { get; set; }

            [Required]
            public decimal Quantity { get; set; }

            public decimal Price { get; set; }
            public decimal Tax { get; set; }
            public decimal Discount { get; set; }
            public decimal TotalCost { get; set; }
            public string? Unit { get; set; }
            public string? ColorCode { get; set; }
        }

        [HttpGet("next-id")]
        public async Task<ActionResult<int>> GetNextId()
        {
            var maxSeq = await _context.StockInVouchers.MaxAsync(v => (int?)v.SequenceNumber) ?? 0;
            return Ok(maxSeq + 1);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var vouchers = await _context.StockInVouchers
                    .AsNoTracking()
                    .Include(v => v.Supplier)
                    .Include(v => v.Customer)
                    .Include(v => v.Items).ThenInclude(i => i.Product)
                    .Include(v => v.Items).ThenInclude(i => i.FinalProduct)
                    .Include(v => v.Items).ThenInclude(i => i.Supplier)
                    .Include(v => v.Items).ThenInclude(i => i.Warehouse)
                    .OrderBy(v => v.SequenceNumber)
                    .ToListAsync();

                var result = vouchers.Select(v => new
                {
                    v.Id,
                    v.SequenceNumber,
                    v.TransferDate,
                    v.WarehouseKeeperName,
                    v.WarehouseKeeperSignature,
                    v.OperatingOrder,
                    v.Notes,
                    v.SourceType,
                    v.SupplierId,
                    SupplierName = v.Supplier != null ? v.Supplier.Name : null,
                    v.CustomerId,
                    CustomerName = v.Customer != null ? v.Customer.Name : null,
                    SourceName = v.SourceType == "Customer" ? v.Customer?.Name : v.Supplier?.Name,
                    Items = v.Items.Select(i => new
                    {
                        i.Id,
                        i.ItemType,
                        i.ProductId,
                        i.FinalProductId,
                        ProductName =
                            !string.IsNullOrWhiteSpace(i.ItemName) ? i.ItemName :
                            i.ItemType == "FinalProduct" ? i.FinalProduct?.Name :
                            i.Product?.Name,
                        ProductCode =
                            !string.IsNullOrWhiteSpace(i.ItemCode) ? i.ItemCode :
                            i.ItemType == "FinalProduct" ? i.FinalProduct?.Code :
                            i.Product?.Code,
                        i.SupplierId,
                        SupplierName = i.Supplier != null ? i.Supplier.Name : null,
                        i.WarehouseId,
                        WarehouseName = i.Warehouse != null ? i.Warehouse.Name : null,
                        i.Quantity,
                        i.Price,
                        i.TotalCost,
                        i.Unit,
                        i.ColorCode
                    })
                });

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"❌ خطأ في جلب سندات الإضافة: {GetInnermostExceptionMessage(ex)}" });
            }
        }

        [HttpGet("{seq:int}")]
        public async Task<IActionResult> GetBySeq(int seq)
        {
            try
            {
                var v = await _context.StockInVouchers
                    .AsNoTracking()
                    .Include(x => x.Supplier)
                    .Include(x => x.Customer)
                    .Include(x => x.Items).ThenInclude(i => i.Product)
                    .Include(x => x.Items).ThenInclude(i => i.FinalProduct)
                    .Include(x => x.Items).ThenInclude(i => i.Supplier)
                    .Include(x => x.Items).ThenInclude(i => i.Warehouse)
                    .FirstOrDefaultAsync(x => x.SequenceNumber == seq);

                if (v == null) return NotFound();

                var result = new
                {
                    v.Id,
                    v.SequenceNumber,
                    v.TransferDate,
                    v.WarehouseKeeperName,
                    v.WarehouseKeeperSignature,
                    v.OperatingOrder,
                    v.Notes,
                    v.SourceType,
                    v.SupplierId,
                    SupplierName = v.Supplier != null ? v.Supplier.Name : null,
                    v.CustomerId,
                    CustomerName = v.Customer != null ? v.Customer.Name : null,
                    SourceName = v.SourceType == "Customer" ? v.Customer?.Name : v.Supplier?.Name,
                    Items = v.Items.Select(i => new
                    {
                        i.Id,
                        i.ItemType,
                        i.ProductId,
                        i.FinalProductId,
                        ProductName =
                            !string.IsNullOrWhiteSpace(i.ItemName) ? i.ItemName :
                            i.ItemType == "FinalProduct" ? i.FinalProduct?.Name :
                            i.Product?.Name,
                        ProductCode =
                            !string.IsNullOrWhiteSpace(i.ItemCode) ? i.ItemCode :
                            i.ItemType == "FinalProduct" ? i.FinalProduct?.Code :
                            i.Product?.Code,
                        i.SupplierId,
                        SupplierName = i.Supplier != null ? i.Supplier.Name : null,
                        i.WarehouseId,
                        WarehouseName = i.Warehouse != null ? i.Warehouse.Name : null,
                        i.Quantity,
                        i.Price,
                        i.TotalCost,
                        i.Unit,
                        i.ColorCode
                    })
                };

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"❌ خطأ في جلب سند الإضافة: {GetInnermostExceptionMessage(ex)}" });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] StockInVoucherCreateDto dto)
        {
            if (dto?.Items == null || dto.Items.Count == 0)
                return BadRequest(new { success = false, message = "⚠️ بيانات السند غير مكتملة!" });

            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var fifo = new WarehouseTransferFifoService(_context);

                try
                {
                    var sourceType = string.Equals(dto.SourceType, "Customer", StringComparison.OrdinalIgnoreCase)
                        ? "Customer"
                        : "Supplier";

                    int? headerSupplierId = null;
                    int? headerCustomerId = null;

                    if (sourceType == "Customer")
                    {
                        headerCustomerId = dto.CustomerId.GetValueOrDefault() > 0
                            ? dto.CustomerId.Value
                            : dto.Items.Select(x => x.CustomerId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                        if (!headerCustomerId.HasValue || headerCustomerId.Value <= 0)
                            return BadRequest(new { success = false, message = "⚠️ العميل مطلوب لكل بند." });

                        var customerExists = await _context.Customers.AnyAsync(c => c.Id == headerCustomerId.Value);
                        if (!customerExists)
                            return BadRequest(new { success = false, message = "❌ العميل غير موجود." });
                    }
                    else
                    {
                        headerSupplierId = dto.Items.Select(x => x.SupplierId.GetValueOrDefault()).FirstOrDefault(x => x > 0);
                        if (!headerSupplierId.HasValue || headerSupplierId.Value <= 0)
                            return BadRequest(new { success = false, message = "⚠️ المورد مطلوب لكل بند." });

                        var supplierExists = await _context.Suppliers.AnyAsync(s => s.Id == headerSupplierId.Value);
                        if (!supplierExists)
                            return BadRequest(new { success = false, message = "❌ المورد غير موجود." });
                    }

                    var maxSeq = await _context.StockInVouchers.MaxAsync(v => (int?)v.SequenceNumber) ?? 0;

                    var entity = new StockInVoucher
                    {
                        SequenceNumber = maxSeq + 1,
                        TransferDate = dto.TransferDate == default ? DateTime.UtcNow : dto.TransferDate,
                        SourceType = sourceType,
                        SupplierId = sourceType == "Supplier" ? headerSupplierId : null,
                        CustomerId = sourceType == "Customer" ? headerCustomerId : null,
                        WarehouseKeeperName = CleanText(dto.WarehouseKeeperName, 150),
                        WarehouseKeeperSignature = dto.WarehouseKeeperSignature,
                        OperatingOrder = CleanText(dto.OperatingOrder, 100),
                        Notes = CleanText(dto.Notes, 500),
                        Items = new List<StockInVoucherItem>()
                    };

                    var baseItems = new List<StockInVoucherItem>();

                    foreach (var it in dto.Items)
                    {
                        var itemType = string.Equals(it.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                            ? "FinalProduct"
                            : "Product";

                        if (it.WarehouseId <= 0)
                            return BadRequest(new { success = false, message = "⚠️ يجب اختيار المستودع لكل بند." });

                        if (it.Quantity <= 0 || it.Quantity > 100000000m)
                            return BadRequest(new { success = false, message = "⚠️ الكمية غير صحيحة." });

                        if (it.Price < 0 || it.Tax < 0 || it.Discount < 0 || it.TotalCost < 0)
                            return BadRequest(new { success = false, message = "⚠️ القيم المالية لا يمكن أن تكون سالبة." });

                        var warehouseExists = await _context.Warehouses.AnyAsync(w => w.Id == it.WarehouseId);
                        if (!warehouseExists)
                            return BadRequest(new { success = false, message = $"⚠️ المستودع رقم {it.WarehouseId} غير موجود في قاعدة البيانات." });

                        int? supplierId = null;
                        int? customerId = null;

                        if (sourceType == "Supplier")
                        {
                            supplierId = it.SupplierId.GetValueOrDefault() > 0 ? it.SupplierId : headerSupplierId;
                            if (!supplierId.HasValue || supplierId.Value <= 0)
                                return BadRequest(new { success = false, message = "⚠️ المورد مطلوب لكل بند." });
                        }
                        else
                        {
                            customerId = headerCustomerId;
                        }

                        if (itemType == "FinalProduct")
                        {
                            var finalProductId = it.FinalProductId.GetValueOrDefault();
                            if (finalProductId <= 0)
                                return BadRequest(new { success = false, message = "⚠️ يجب اختيار المنتج التام لكل بند." });

                            var finalProduct = await _context.FinalProducts
                                .AsNoTracking()
                                .Include(p => p.Components)
                                .Include(p => p.IndirectCosts)
                                .FirstOrDefaultAsync(p => p.Id == finalProductId);

                            if (finalProduct == null)
                                return BadRequest(new { success = false, message = $"⚠️ المنتج التام رقم {finalProductId} غير موجود في قاعدة البيانات." });

                            var industrialCost = CalculateFinalProductIndustrialCost(finalProduct);

                            baseItems.Add(new StockInVoucherItem
                            {
                                ItemType = "FinalProduct",
                                ProductId = null,
                                FinalProductId = finalProduct.Id,
                                ItemName = CleanText(finalProduct.Name, 250),
                                ItemCode = CleanText(finalProduct.Code, 100),
                                SupplierId = supplierId,
                                CustomerId = customerId,
                                WarehouseId = it.WarehouseId,
                                Quantity = it.Quantity,
                                Price = industrialCost,
                                Tax = 0,
                                Discount = 0,
                                TotalCost = Math.Round(industrialCost * it.Quantity, 2),
                                RemainingQuantity = it.Quantity,
                                Unit = CleanText(!string.IsNullOrWhiteSpace(it.Unit) ? it.Unit : (finalProduct.Unit ?? "حبة"), 50),
                                ColorCode = CleanText(it.ColorCode, 50) ?? ""
                            });

                            continue;
                        }

                        var productId = it.ProductId.GetValueOrDefault();
                        if (productId <= 0)
                            return BadRequest(new { success = false, message = "⚠️ يجب اختيار الصنف لكل بند." });

                        var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
                        if (product == null)
                            return BadRequest(new { success = false, message = $"⚠️ الصنف رقم {productId} غير موجود في قاعدة البيانات." });

                        var rawPrice = Math.Round(it.Price, 2);

                        baseItems.Add(new StockInVoucherItem
                        {
                            ItemType = "Product",
                            ProductId = product.Id,
                            FinalProductId = null,
                            ItemName = CleanText(product.Name, 250),
                            ItemCode = CleanText(product.Code, 100),
                            SupplierId = supplierId,
                            CustomerId = customerId,
                            WarehouseId = it.WarehouseId,
                            Quantity = it.Quantity,
                            Price = rawPrice,
                            Tax = 0,
                            Discount = 0,
                            TotalCost = Math.Round(rawPrice * it.Quantity, 2),
                            RemainingQuantity = it.Quantity,
                            Unit = CleanText(!string.IsNullOrWhiteSpace(it.Unit) ? it.Unit : (product.Unit ?? "حبة"), 50),
                            ColorCode = CleanText(it.ColorCode, 50) ?? ""
                        });
                    }

                    var expandedItems = new List<StockInVoucherItem>();

                    foreach (var it in baseItems)
                    {
                        if (it.ItemType == "FinalProduct")
                        {
                            expandedItems.Add(CloneItemForInsert(it, it.Quantity, it.Price));
                            continue;
                        }

                        var qtyToAdd = it.Quantity;
                        var manualPrice = it.Price > 0 ? it.Price : 0m;
                        var productId = it.ProductId!.Value;

                        var purchaseBatches = await _context.PurchaseInvoiceItems
                            .AsNoTracking()
                            .Where(pi => pi.ProductId == productId && pi.PurchaseInvoice != null)
                            .Include(pi => pi.PurchaseInvoice)
                            .OrderBy(pi => pi.PurchaseInvoice!.InvoiceDate)
                            .ThenBy(pi => pi.Id)
                            .Select(pi => new
                            {
                                pi.Id,
                                pi.Price,
                                Qty = pi.Quantity,
                                InvoiceDate = pi.PurchaseInvoice!.InvoiceDate
                            })
                            .ToListAsync();

                        var alreadyStockedTotal = await _context.StockInVoucherItems
                            .AsNoTracking()
                            .Where(si => si.ItemType == "Product" && si.ProductId == productId)
                            .SumAsync(si => (decimal?)si.Quantity) ?? 0m;

                        if (purchaseBatches.Count == 0)
                        {
                            expandedItems.Add(CloneItemForInsert(it, qtyToAdd, manualPrice));
                            continue;
                        }

                        var remaining = qtyToAdd;

                        foreach (var batch in purchaseBatches)
                        {
                            if (remaining <= 0) break;

                            var batchQty = batch.Qty;
                            var consumedFromThisBatch = Math.Min(batchQty, alreadyStockedTotal);
                            alreadyStockedTotal -= consumedFromThisBatch;

                            var available = batchQty - consumedFromThisBatch;
                            if (available <= 0) continue;

                            var take = Math.Min(available, remaining);
                            expandedItems.Add(CloneItemForInsert(it, take, batch.Price));
                            remaining -= take;
                        }

                        if (remaining > 0)
                        {
                            var fallbackPrice = manualPrice > 0 ? manualPrice : purchaseBatches.Last().Price;
                            expandedItems.Add(CloneItemForInsert(it, remaining, fallbackPrice));
                        }
                    }

                    var unpriced = expandedItems.FirstOrDefault(x => x.ItemType == "Product" && x.Price <= 0);
                    if (unpriced != null)
                        throw new WarehouseFifoException($"لم يتم حفظ الإضافة: سعر الصنف {unpriced.ItemCode} غير موجب بعد تحديد مصدر التكلفة. راجع بند فاتورة الشراء أو سعر الرصيد الافتتاحي.");

                    foreach (var it in expandedItems)
                    {
                        it.Product = null;
                        it.FinalProduct = null;
                        it.Supplier = null;
                        it.Customer = null;
                        it.Warehouse = null;
                    }

                    var mergedItems = expandedItems
                        .GroupBy(i => new
                        {
                            i.WarehouseId,
                            i.ItemType,
                            i.ProductId,
                            i.FinalProductId,
                            i.Price,
                            i.ColorCode,
                            i.Unit,
                            i.SupplierId,
                            i.CustomerId,
                            i.ItemName,
                            i.ItemCode
                        })
                        .Select(g =>
                        {
                            var first = g.First();
                            first.Quantity = g.Sum(x => x.Quantity);
                            first.TotalCost = Math.Round(first.Price * first.Quantity, 2);
                            first.RemainingQuantity = first.Quantity;
                            return first;
                        })
                        .ToList();

                    entity.Items = mergedItems;
                    _context.StockInVouchers.Add(entity);

                    var stockGroups = entity.Items
                        .GroupBy(i => new { i.WarehouseId, i.ItemType, i.ProductId, i.FinalProductId });

                    foreach (var group in stockGroups)
                    {
                        var warehouseId = group.Key.WarehouseId;
                        var itemType = group.Key.ItemType;
                        var productId = group.Key.ProductId;
                        var finalProductId = group.Key.FinalProductId;
                        var totalQty = group.Sum(x => x.Quantity);

                        WarehouseStock? stock;
                        if (itemType == "FinalProduct")
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(ws =>
                                ws.WarehouseId == warehouseId &&
                                ws.FinalProductId == finalProductId);
                        }
                        else
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(ws =>
                                ws.WarehouseId == warehouseId &&
                                ws.ProductId == productId &&
                                (ws.FinalProductId == null || ws.FinalProductId == 0));
                        }

                        if (stock == null)
                        {
                            _context.WarehouseStocks.Add(new WarehouseStock
                            {
                                WarehouseId = warehouseId,
                                ItemType = itemType,
                                ProductId = itemType == "Product" ? productId : null,
                                FinalProductId = itemType == "FinalProduct" ? finalProductId : null,
                                Quantity = totalQty
                            });
                        }
                        else
                        {
                            stock.ItemType = itemType;
                            if (itemType == "FinalProduct")
                            {
                                stock.ProductId = null;
                                stock.FinalProductId = finalProductId;
                            }
                            else
                            {
                                stock.ProductId = productId;
                                stock.FinalProductId = null;
                            }

                            stock.Quantity += totalQty;
                        }
                    }

                    await _context.SaveChangesAsync();
                    await fifo.RebuildAsync(entity.Items.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue).Select(x => x.ProductId!.Value));
                    await tx.CommitAsync();

                    return CreatedAtAction(nameof(GetBySeq), new { seq = entity.SequenceNumber }, new { success = true, data = entity.SequenceNumber, entity.SequenceNumber });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    var deepMsg = GetInnermostExceptionMessage(ex);
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new { success = false, message = $"❌ خطأ داخلي في حفظ سند الإضافة: {deepMsg}", data = deepMsg });
                }
            });
        }


        // PUT /api/StockInVoucher/{id}
        // تعديل آمن لسند الإضافة: لا يُسمح إلا لـ Accounts.Manage أو *.
        // يتم عكس أثر السند القديم من WarehouseStocks ثم تطبيق السند الجديد داخل Transaction واحدة.
        // حفاظًا على FIFO والتقارير: إذا كان قد تم الصرف من أي Lot تابع لهذا السند، نرفض التعديل.
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] StockInVoucherCreateDto dto)
        {
            if (!CanManageVoucherEdits())
                return Forbid();

            if (id <= 0 || dto?.Items == null || dto.Items.Count == 0)
                return BadRequest(new { success = false, message = "⚠️ بيانات سند الإضافة غير مكتملة." });

            if (!ModelState.IsValid)
                return ValidationProblem(ModelState);

            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync<IActionResult>(async () =>
            {
                _context.ChangeTracker.Clear();
                await using var tx = await _context.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
                var fifo = new WarehouseTransferFifoService(_context);

                try
                {
                    var voucher = await _context.StockInVouchers
                        .Include(v => v.Items)
                        .FirstOrDefaultAsync(v => v.Id == id);

                    if (voucher == null)
                        return NotFound(new { success = false, message = "❌ سند الإضافة غير موجود." });

                    var oldItems = voucher.Items.ToList();
                    var oldById = oldItems.ToDictionary(x => x.Id);
                    var submittedIds = dto.Items.Where(x => x.Id != 0).Select(x => x.Id).ToList();
                    if (submittedIds.Any(x => x < 0 || !oldById.ContainsKey(x)) ||
                        submittedIds.Distinct().Count() != submittedIds.Count)
                        return BadRequest(new { success = false, message = "معرف بند غير صالح أو مكرر في السند." });

                    // Preserve unchanged rows, their historical prices and FIFO source keys.
                    // Header date/source changes affect every lot and must pass the usage guard.
                    var sameHeader = (dto.TransferDate == default || dto.TransferDate == voucher.TransferDate)
                        && string.Equals(dto.SourceType ?? "Supplier", voucher.SourceType, StringComparison.OrdinalIgnoreCase);
                    var preservedItems = new List<StockInVoucherItem>();
                    foreach (var incoming in dto.Items.Where(x => x.Id > 0))
                    {
                        var old = oldById[incoming.Id];
                        var incomingCustomer = incoming.CustomerId.GetValueOrDefault() > 0 ? incoming.CustomerId : dto.CustomerId;
                        if (sameHeader && old.ProductId == incoming.ProductId && old.FinalProductId == incoming.FinalProductId
                            && string.Equals(old.ItemType, incoming.ItemType ?? "Product", StringComparison.OrdinalIgnoreCase)
                            && old.WarehouseId == incoming.WarehouseId && old.Quantity == incoming.Quantity
                            && old.Price == Math.Round(incoming.Price, 2)
                            && (old.Unit ?? "") == (incoming.Unit ?? "")
                            && (old.ColorCode ?? "") == (incoming.ColorCode ?? "")
                            && (voucher.SourceType == "Customer" ? old.CustomerId == incomingCustomer : old.SupplierId == incoming.SupplierId))
                            preservedItems.Add(old);
                    }
                    var preservedIds = preservedItems.Select(x => x.Id).ToHashSet();
                    var changedOldItems = oldItems.Where(x => !preservedIds.Contains(x.Id)).ToList();
                    var changedIncomingItems = dto.Items.Where(x => !preservedIds.Contains(x.Id)).ToList();
                    await fifo.GuardReceiptChangeAsync(changedOldItems);
                    if (changedOldItems.Any(x => x.RemainingQuantity < x.Quantity))
                        return Conflict(new { success = false, message = "البند المطلوب تغييره أو حذفه مستخدم بالفعل؛ لم يتم تغيير تكلفة الحركات السابقة. يمكنك تعديل باقي البنود أو بيانات السند الوصفية." });
                    var affectedProducts = changedOldItems.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue)
                        .Select(x => x.ProductId!.Value)
                        .Concat(changedIncomingItems.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue)
                            .Select(x => x.ProductId!.Value)).Distinct().ToList();

                    // 1) عكس أثر السند القديم من الرصيد.
                    foreach (var oldItem in changedOldItems)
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

                        if (stock != null)
                        {
                            stock.Quantity -= oldItem.Quantity;
                            if (stock.Quantity < 0)
                                throw new WarehouseFifoException("رصيد المستودع لا يكفي لعكس البند المطلوب تعديله؛ لم يتم الحفظ.");
                        }
                    }

                    _context.StockInVoucherItems.RemoveRange(changedOldItems);
                    foreach (var removed in changedOldItems) voucher.Items.Remove(removed);
                    await _context.SaveChangesAsync();

                    // 2) تحقق من رأس السند الجديد.
                    var sourceType = string.Equals(dto.SourceType, "Customer", StringComparison.OrdinalIgnoreCase)
                        ? "Customer"
                        : "Supplier";

                    int? headerSupplierId = null;
                    int? headerCustomerId = null;

                    if (sourceType == "Customer")
                    {
                        headerCustomerId = dto.CustomerId.GetValueOrDefault() > 0
                            ? dto.CustomerId.Value
                            : dto.Items.Select(x => x.CustomerId.GetValueOrDefault()).FirstOrDefault(x => x > 0);

                        if (!headerCustomerId.HasValue || headerCustomerId.Value <= 0)
                            return BadRequest(new { success = false, message = "⚠️ العميل مطلوب." });

                        if (!await _context.Customers.AnyAsync(c => c.Id == headerCustomerId.Value))
                            return BadRequest(new { success = false, message = "❌ العميل غير موجود." });
                    }
                    else
                    {
                        headerSupplierId = dto.Items
                            .Select(x => x.SupplierId.GetValueOrDefault())
                            .FirstOrDefault(x => x > 0);

                        if (!headerSupplierId.HasValue || headerSupplierId.Value <= 0)
                            return BadRequest(new { success = false, message = "⚠️ المورد مطلوب." });

                        if (!await _context.Suppliers.AnyAsync(s => s.Id == headerSupplierId.Value))
                            return BadRequest(new { success = false, message = "❌ المورد غير موجود." });
                    }

                    // 3) تحديث الرأس مع الحفاظ على رقم السند نفسه والتوقيع القديم إذا لم يرسل توقيع جديد.
                    voucher.TransferDate = dto.TransferDate == default ? voucher.TransferDate : dto.TransferDate;
                    voucher.SourceType = sourceType;
                    voucher.SupplierId = sourceType == "Supplier" ? headerSupplierId : null;
                    voucher.CustomerId = sourceType == "Customer" ? headerCustomerId : null;
                    voucher.WarehouseKeeperName = CleanText(dto.WarehouseKeeperName, 150);
                    if (!string.IsNullOrWhiteSpace(dto.WarehouseKeeperSignature))
                        voucher.WarehouseKeeperSignature = dto.WarehouseKeeperSignature;
                    voucher.OperatingOrder = CleanText(dto.OperatingOrder, 100);
                    voucher.Notes = CleanText(dto.Notes, 500);

                    // 4) بناء البنود الجديدة بنفس منطق الإنشاء.
                    var baseItems = new List<StockInVoucherItem>();

                    foreach (var it in changedIncomingItems)
                    {
                        var itemType = string.Equals(it.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                            ? "FinalProduct"
                            : "Product";

                        if (it.WarehouseId <= 0)
                            return BadRequest(new { success = false, message = "⚠️ يجب اختيار المستودع لكل بند." });

                        if (it.Quantity <= 0 || it.Quantity > 100000000m)
                            return BadRequest(new { success = false, message = "⚠️ الكمية غير صحيحة." });

                        if (it.Price < 0 || it.Tax < 0 || it.Discount < 0 || it.TotalCost < 0)
                            return BadRequest(new { success = false, message = "⚠️ القيم المالية لا يمكن أن تكون سالبة." });

                        if (!await _context.Warehouses.AnyAsync(w => w.Id == it.WarehouseId))
                            return BadRequest(new { success = false, message = $"⚠️ المستودع رقم {it.WarehouseId} غير موجود." });

                        int? supplierId = sourceType == "Supplier"
                            ? (it.SupplierId.GetValueOrDefault() > 0 ? it.SupplierId : headerSupplierId)
                            : null;

                        int? customerId = sourceType == "Customer" ? headerCustomerId : null;

                        if (itemType == "FinalProduct")
                        {
                            var finalProductId = it.FinalProductId.GetValueOrDefault();
                            if (finalProductId <= 0)
                                return BadRequest(new { success = false, message = "⚠️ يجب اختيار المنتج التام." });

                            var finalProduct = await _context.FinalProducts
                                .AsNoTracking()
                                .Include(p => p.Components)
                                .Include(p => p.IndirectCosts)
                                .FirstOrDefaultAsync(p => p.Id == finalProductId);

                            if (finalProduct == null)
                                return BadRequest(new { success = false, message = "❌ المنتج التام غير موجود." });

                            var industrialCost = CalculateFinalProductIndustrialCost(finalProduct);

                            baseItems.Add(new StockInVoucherItem
                            {
                                ItemType = "FinalProduct",
                                ProductId = null,
                                FinalProductId = finalProduct.Id,
                                ItemName = CleanText(finalProduct.Name, 250),
                                ItemCode = CleanText(finalProduct.Code, 100),
                                SupplierId = supplierId,
                                CustomerId = customerId,
                                WarehouseId = it.WarehouseId,
                                Quantity = it.Quantity,
                                Price = industrialCost,
                                Tax = 0,
                                Discount = 0,
                                TotalCost = Math.Round(industrialCost * it.Quantity, 2),
                                RemainingQuantity = it.Quantity,
                                Unit = CleanText(!string.IsNullOrWhiteSpace(it.Unit) ? it.Unit : (finalProduct.Unit ?? "حبة"), 50),
                                ColorCode = CleanText(it.ColorCode, 50) ?? ""
                            });

                            continue;
                        }

                        var productId = it.ProductId.GetValueOrDefault();
                        if (productId <= 0)
                            return BadRequest(new { success = false, message = "⚠️ يجب اختيار الصنف." });

                        var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
                        if (product == null)
                            return BadRequest(new { success = false, message = "❌ الصنف غير موجود." });

                        baseItems.Add(new StockInVoucherItem
                        {
                            ItemType = "Product",
                            ProductId = product.Id,
                            FinalProductId = null,
                            ItemName = CleanText(product.Name, 250),
                            ItemCode = CleanText(product.Code, 100),
                            SupplierId = supplierId,
                            CustomerId = customerId,
                            WarehouseId = it.WarehouseId,
                            Quantity = it.Quantity,
                            Price = Math.Round(it.Price, 2),
                            Tax = 0,
                            Discount = 0,
                            TotalCost = Math.Round(Math.Round(it.Price, 2) * it.Quantity, 2),
                            RemainingQuantity = it.Quantity,
                            Unit = CleanText(!string.IsNullOrWhiteSpace(it.Unit) ? it.Unit : (product.Unit ?? "حبة"), 50),
                            ColorCode = CleanText(it.ColorCode, 50) ?? ""
                        });
                    }

                    var expandedItems = new List<StockInVoucherItem>();

                    foreach (var it in baseItems)
                    {
                        if (it.ItemType == "FinalProduct")
                        {
                            expandedItems.Add(CloneItemForInsert(it, it.Quantity, it.Price));
                            continue;
                        }

                        var qtyToAdd = it.Quantity;
                        var manualPrice = it.Price > 0 ? it.Price : 0m;
                        var productId = it.ProductId!.Value;

                        var purchaseBatches = await _context.PurchaseInvoiceItems
                            .AsNoTracking()
                            .Where(pi => pi.ProductId == productId && pi.PurchaseInvoice != null)
                            .Include(pi => pi.PurchaseInvoice)
                            .OrderBy(pi => pi.PurchaseInvoice!.InvoiceDate)
                            .ThenBy(pi => pi.Id)
                            .Select(pi => new
                            {
                                pi.Id,
                                pi.Price,
                                Qty = pi.Quantity,
                                InvoiceDate = pi.PurchaseInvoice!.InvoiceDate
                            })
                            .ToListAsync();

                        // لا نحسب بنود السند الجاري لأنها حُذفت بالفعل من التتبع/الداتابيز.
                        var alreadyStockedTotal = await _context.StockInVoucherItems
                            .AsNoTracking()
                            .Where(si => si.ItemType == "Product" && si.ProductId == productId)
                            .SumAsync(si => (decimal?)si.Quantity) ?? 0m;

                        if (purchaseBatches.Count == 0)
                        {
                            expandedItems.Add(CloneItemForInsert(it, qtyToAdd, manualPrice));
                            continue;
                        }

                        var remaining = qtyToAdd;

                        foreach (var batch in purchaseBatches)
                        {
                            if (remaining <= 0) break;

                            var batchQty = batch.Qty;
                            var consumedFromThisBatch = Math.Min(batchQty, alreadyStockedTotal);
                            alreadyStockedTotal -= consumedFromThisBatch;

                            var available = batchQty - consumedFromThisBatch;
                            if (available <= 0) continue;

                            var take = Math.Min(available, remaining);
                            expandedItems.Add(CloneItemForInsert(it, take, batch.Price));
                            remaining -= take;
                        }

                        if (remaining > 0)
                        {
                            var fallbackPrice = manualPrice > 0 ? manualPrice : purchaseBatches.Last().Price;
                            expandedItems.Add(CloneItemForInsert(it, remaining, fallbackPrice));
                        }
                    }

                    var unpriced = expandedItems.FirstOrDefault(x => x.ItemType == "Product" && x.Price <= 0);
                    if (unpriced != null)
                        throw new WarehouseFifoException($"لم يتم حفظ تعديل الإضافة: سعر الصنف {unpriced.ItemCode} غير موجب بعد تحديد مصدر التكلفة. راجع بند فاتورة الشراء أو سعر الرصيد الافتتاحي.");

                    var mergedItems = expandedItems
                        .GroupBy(i => new
                        {
                            i.WarehouseId,
                            i.ItemType,
                            i.ProductId,
                            i.FinalProductId,
                            i.Price,
                            i.ColorCode,
                            i.Unit,
                            i.SupplierId,
                            i.CustomerId,
                            i.ItemName,
                            i.ItemCode
                        })
                        .Select(g =>
                        {
                            var first = g.First();
                            first.Quantity = g.Sum(x => x.Quantity);
                            first.TotalCost = Math.Round(first.Price * first.Quantity, 2);
                            first.RemainingQuantity = first.Quantity;
                            first.StockInVoucherId = voucher.Id;
                            return first;
                        })
                        .ToList();

                    foreach (var added in mergedItems) voucher.Items.Add(added);

                    // 5) تطبيق أثر البنود الجديدة على WarehouseStocks.
                    foreach (var group in mergedItems.GroupBy(i => new
                    {
                        i.WarehouseId,
                        i.ItemType,
                        i.ProductId,
                        i.FinalProductId
                    }))
                    {
                        var totalQty = group.Sum(x => x.Quantity);

                        WarehouseStock? stock;
                        if (string.Equals(group.Key.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase))
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(ws =>
                                ws.WarehouseId == group.Key.WarehouseId &&
                                ws.FinalProductId == group.Key.FinalProductId);
                        }
                        else
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(ws =>
                                ws.WarehouseId == group.Key.WarehouseId &&
                                ws.ProductId == group.Key.ProductId &&
                                (ws.FinalProductId == null || ws.FinalProductId == 0));
                        }

                        if (stock == null)
                        {
                            _context.WarehouseStocks.Add(new WarehouseStock
                            {
                                WarehouseId = group.Key.WarehouseId,
                                ItemType = group.Key.ItemType,
                                ProductId = string.Equals(group.Key.ItemType, "Product", StringComparison.OrdinalIgnoreCase)
                                    ? group.Key.ProductId
                                    : null,
                                FinalProductId = string.Equals(group.Key.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                                    ? group.Key.FinalProductId
                                    : null,
                                Quantity = totalQty
                            });
                        }
                        else
                        {
                            stock.Quantity += totalQty;
                        }
                    }

                    await _context.SaveChangesAsync();
                    if (affectedProducts.Count > 0)
                        await fifo.RebuildAsync(affectedProducts);
                    await tx.CommitAsync();

                    return Ok(new
                    {
                        success = true,
                        message = "✅ تم تعديل سند الإضافة وتحديث رصيد المستودع بنجاح.",
                        data = voucher.SequenceNumber
                    });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new
                    {
                        success = false,
                        message = $"❌ خطأ أثناء تعديل سند الإضافة: {GetInnermostExceptionMessage(ex)}"
                    });
                }
            });
        }

        private static string GetInnermostExceptionMessage(Exception ex)
        {
            var current = ex;
            while (current.InnerException != null)
            {
                current = current.InnerException;
            }
            return current.Message;
        }

        private static decimal CalculateFinalProductIndustrialCost(FinalProduct finalProduct)
        {
            var directMaterials = finalProduct.Components?.Sum(c =>
                c.UnitCost > 0
                    ? Convert.ToDecimal(c.UnitCost)
                    : Convert.ToDecimal(c.Quantity) * Convert.ToDecimal(c.Price)) ?? 0m;

            var industrialIndirect = finalProduct.IndirectCosts?
                .Where(c => IsIndustrialClassification(c.MainClassification) || IsIndustrialClassification(c.AccountName))
                .Sum(c => Convert.ToDecimal(c.UnitCost)) ?? 0m;

            return Math.Round(directMaterials + industrialIndirect, 2);
        }

        private static bool IsIndustrialClassification(string? value)
        {
            var text = (value ?? "").Trim();
            return text.Contains("تكلفة الرواتب")
                || text.Contains("الأجور الأنتاجية")
                || text.Contains("الأجور الإنتاجية")
                || text.Contains("الاجور انتاجي")
                || text.Contains("المصاريف التشغيلية الإضافية")
                || text.Contains("المصاريف التشغيليه الاضافيه");
        }

        private static StockInVoucherItem CloneItemForInsert(StockInVoucherItem source, decimal quantity, decimal price)
        {
            return new StockInVoucherItem
            {
                ItemType = source.ItemType,
                ProductId = source.ProductId,
                FinalProductId = source.FinalProductId,
                ItemName = source.ItemName,
                ItemCode = source.ItemCode,
                SupplierId = source.SupplierId,
                CustomerId = source.CustomerId,
                WarehouseId = source.WarehouseId,
                Unit = source.Unit,
                ColorCode = source.ColorCode,
                Quantity = quantity,
                Price = price,
                Tax = source.Tax,
                Discount = source.Discount,
                TotalCost = price * quantity,
                RemainingQuantity = quantity
            };
        }

        private static string? CleanText(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var cleaned = value.Trim()
                .Replace("<", "")
                .Replace(">", "")
                .Replace("script", "", StringComparison.OrdinalIgnoreCase);
            return cleaned.Length <= maxLength ? cleaned : cleaned[..maxLength];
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
                    var voucher = await _context.StockInVouchers
                        .Include(v => v.Items)
                        .FirstOrDefaultAsync(v => v.Id == id);

                    if (voucher == null)
                        return NotFound(new { success = false, message = "❌ سند الإضافة غير موجود." });

                    var affectedProducts = voucher.Items.Where(x => x.ProductId.HasValue && !x.FinalProductId.HasValue).Select(x => x.ProductId!.Value).ToList();
                    await fifo.GuardReceiptChangeAsync(voucher.Items);
                    foreach (var item in voucher.Items)
                    {
                        bool isFinal = string.Equals(item.ItemType, "FinalProduct", StringComparison.OrdinalIgnoreCase)
                                       || item.FinalProductId.HasValue;

                        WarehouseStock? stock;
                        if (isFinal)
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == item.WarehouseId &&
                                s.FinalProductId == item.FinalProductId);
                        }
                        else
                        {
                            stock = await _context.WarehouseStocks.FirstOrDefaultAsync(s =>
                                s.WarehouseId == item.WarehouseId &&
                                s.ProductId == item.ProductId &&
                                (s.FinalProductId == null || s.FinalProductId == 0));
                        }

                        if (stock != null)
                        {
                            stock.Quantity -= item.Quantity;
                            if (stock.Quantity < 0) stock.Quantity = 0;
                        }
                    }

                    _context.StockInVoucherItems.RemoveRange(voucher.Items);
                    _context.StockInVouchers.Remove(voucher);

                    await _context.SaveChangesAsync();
                    await fifo.RebuildAsync(affectedProducts);
                    await tx.CommitAsync();

                    return Ok(new { success = true, message = "✅ تم إلغاء سند الإضافة وخصم الكميات من المستودع بنجاح." });
                }
                catch (Exception ex)
                {
                    await tx.RollbackAsync();
                    return StatusCode(ex is WarehouseFifoException ? 400 : 500, new { success = false, message = $"❌ خطأ أثناء الحذف: {GetInnermostExceptionMessage(ex)}" });
                }
            });
        }
    }
}
