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
    public class OperationOrderController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public OperationOrderController(InventoryDbContext context)
        {
            _context = context;
        }

        // ====== بيانات مساعدة للشاشة ======

        // GET /api/OperationOrder/customers
        [HttpGet("customers")]
        public async Task<IActionResult> GetCustomers()
        {
            var customers = await _context.Customers
                .AsNoTracking()
                .OrderBy(c => c.Name)
                .Select(c => new CustomerLookupDto { Id = c.Id, Name = c.Name })
                .ToListAsync();

            return Ok(customers);
        }

        // GET /api/OperationOrder/customers/{customerId}/last-sales-date
        [HttpGet("customers/{customerId:int}/last-sales-date")]
        public async Task<IActionResult> GetLastSalesOrderDate(int customerId)
        {
            var lastDate = await _context.SalesOrder
                .Where(o => o.CustomerId == customerId)
                .OrderByDescending(o => o.CreationDate)
                .Select(o => (DateTime?)o.CreationDate)
                .FirstOrDefaultAsync();

            return Ok(new { salesOrderDate = lastDate });
        }

        // GET /api/OperationOrder/products/search?q=فيرونا
        [HttpGet("products/search")]
        public async Task<IActionResult> SearchProducts([FromQuery] string q)
        {
            q = (q ?? "").Trim();
            if (q.Length == 0) return Ok(new List<FinalProductSearchResultDto>());

            var results = await _context.FinalProducts
                .AsNoTracking()
                .Where(fp => fp.Code.Contains(q) || fp.Name.Contains(q))
                .OrderBy(fp => fp.Name)
                .Take(15)
                .Select(fp => new FinalProductSearchResultDto
                {
                    Code = fp.Code,
                    Name = fp.Name,
                    ColorCode = fp.ColorCode,
                    Unit = fp.Unit,
                    ProductionDurationHours = fp.ProductionDurationHours
                })
                .ToListAsync();

            return Ok(results);
        }

        // GET /api/OperationOrder/next-number
        [HttpGet("next-number")]
        public async Task<IActionResult> GetNextOrderNumber()
        {
            var max = await _context.OperationOrders.AnyAsync()
                ? await _context.OperationOrders.MaxAsync(o => o.OrderNumber)
                : 0;
            return Ok(new { orderNumber = max + 1 });
        }

        // ====== البحث/المعاينة ======

        // GET /api/OperationOrder/{orderNumber}
        [HttpGet("{orderNumber:int}")]
        public async Task<IActionResult> GetByOrderNumber(int orderNumber)
        {
            var order = await _context.OperationOrders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
                return NotFound(new { success = false, data = "لا يوجد أمر إنتاج محفوظ بهذا الرقم / No saved production order with this number" });

            await ApplyLiveProductNames(order);
            return Ok(order);
        }

        // GET /api/OperationOrder
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var orders = await _context.OperationOrders
                .Include(o => o.Items)
                .AsNoTracking()
                .OrderByDescending(o => o.OrderNumber)
                .ToListAsync();

            var allCodes = orders
                .SelectMany(o => o.Items)
                .Select(i => (i.ProductCode ?? string.Empty).Trim())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct()
                .ToList();

            var finalProducts = await _context.FinalProducts
                .AsNoTracking()
                .Where(fp => allCodes.Contains(fp.Code))
                .Select(fp => new
                {
                    fp.Code,
                    fp.Name,
                    fp.ColorCode
                })
                .ToListAsync();

            var nameByCode = finalProducts
                .GroupBy(fp => fp.Code)
                .ToDictionary(g => g.Key, g => g.First().Name);

            var colorByCode = finalProducts
                .GroupBy(fp => fp.Code)
                .ToDictionary(g => g.Key, g => g.First().ColorCode ?? string.Empty);

            foreach (var order in orders)
            {
                foreach (var item in order.Items)
                {
                    item.ProductName = ProductNameResolver.Resolve(
                        nameByCode,
                        item.ProductCode,
                        item.ProductName);

                    // إصلاح: المحافظة على كود اللون من البند أولاً، وإذا كان فارغاً يتم الاعتماد على المنتج التام
                    if (string.IsNullOrWhiteSpace(item.ColorCode) &&
                        !string.IsNullOrWhiteSpace(item.ProductCode) &&
                        colorByCode.TryGetValue(item.ProductCode, out var liveColor))
                    {
                        item.ColorCode = liveColor;
                    }
                }
            }

            return Ok(orders);
        }

        private async Task ApplyLiveProductNames(OperationOrders order)
        {
            var codes = order.Items
                .Select(i => (i.ProductCode ?? string.Empty).Trim())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct()
                .ToList();

            var finalProducts = await _context.FinalProducts
                .AsNoTracking()
                .Where(fp => codes.Contains(fp.Code))
                .Select(fp => new
                {
                    fp.Code,
                    fp.Name,
                    fp.ColorCode
                })
                .ToListAsync();

            var nameByCode = finalProducts
                .GroupBy(fp => fp.Code)
                .ToDictionary(g => g.Key, g => g.First().Name);

            var colorByCode = finalProducts
                .GroupBy(fp => fp.Code)
                .ToDictionary(g => g.Key, g => g.First().ColorCode ?? string.Empty);

            foreach (var item in order.Items)
            {
                item.ProductName = ProductNameResolver.Resolve(
                    nameByCode,
                    item.ProductCode,
                    item.ProductName);

                // إصلاح: عدم مسح قيمة ColorCode إذا كانت موجودة في قاعدة البيانات بالفعل
                if (string.IsNullOrWhiteSpace(item.ColorCode) &&
                    !string.IsNullOrWhiteSpace(item.ProductCode) &&
                    colorByCode.TryGetValue(item.ProductCode, out var liveColor))
                {
                    item.ColorCode = liveColor;
                }
            }
        }

        // ====== إنشاء / تعديل ======
        [HttpPost]
        public async Task<IActionResult> CreateOrUpdate([FromBody] OperationOrderCreateDto dto)
        {
            if (dto == null)
                return BadRequest(new { success = false, data = "بيانات غير صحيحة / Invalid payload" });

            if (dto.Items == null || dto.Items.Count == 0)
                return BadRequest(new { success = false, data = "يجب إضافة بند واحد على الأقل / Add at least one item" });

            var invalidLine = dto.Items.Select((x, i) => new { Item = x, Index = i + 1 })
                .FirstOrDefault(x =>
                    string.IsNullOrWhiteSpace(x.Item.ProductCode) ||
                    x.Item.Quantity <= 0);

            if (invalidLine != null)
                return BadRequest(new { success = false, data = $"بيانات البند رقم {invalidLine.Index} غير صحيحة / Invalid data in line {invalidLine.Index}" });

            var requestedCodes = dto.Items
                .Select(i => (i.ProductCode ?? string.Empty).Trim())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct()
                .ToList();

            // نجلب المنتجات المطلوبة ثم نطابق الكود بعد Trim وبشكل غير حساس لحالة الأحرف.
            // هذا يمنع رفض أمر صحيح بسبب مسافة زائدة أو اختلاف upper/lower case فقط.
            var liveProducts = await _context.FinalProducts
                .AsNoTracking()
                .Where(fp => requestedCodes.Contains(fp.Code))
                .Select(fp => new
                {
                    fp.Code,
                    fp.Name,
                    fp.Unit,
                    fp.ColorCode,
                    fp.ProductionDurationHours
                })
                .ToListAsync();

            foreach (var itemDto in dto.Items)
            {
                var requestedCode = (itemDto.ProductCode ?? string.Empty).Trim();
                var liveProduct = liveProducts.FirstOrDefault(fp =>
                    string.Equals(
                        (fp.Code ?? string.Empty).Trim(),
                        requestedCode,
                        StringComparison.OrdinalIgnoreCase));

                if (liveProduct == null)
                    return BadRequest(new
                    {
                        success = false,
                        data = $"كود المنتج '{requestedCode}' غير موجود في المنتجات التامة / Final product code not found"
                    });

                itemDto.ProductCode = liveProduct.Code;
                itemDto.ProductName = liveProduct.Name;
                itemDto.Unit = liveProduct.Unit;

                // أولوية للون المكتوب في الفرونت إند، ثم اللون المعتمد في FinalProducts
                itemDto.ColorCode = !string.IsNullOrWhiteSpace(itemDto.ColorCode)
                    ? itemDto.ColorCode
                    : (liveProduct.ColorCode ?? string.Empty);

                itemDto.ProductionDurationHours = liveProduct.ProductionDurationHours;
            }

            OperationOrders order;

            if (dto.Id.HasValue && dto.Id.Value > 0)
            {
                order = await _context.OperationOrders
                    .Include(o => o.Items)
                    .FirstOrDefaultAsync(o => o.Id == dto.Id.Value);

                if (order == null)
                    return NotFound(new { success = false, data = "أمر التشغيل غير موجود / Operation order not found" });

                if (order.IsClosed)
                    return Conflict(new { success = false, data = "الأمر مقفول نهائيًا ولا يمكن تعديله / This order is closed and cannot be edited" });

                order.CustomerId = dto.CustomerId;
                order.CustomerName = dto.CustomerName ?? order.CustomerName;
                order.SalesOrderDate = dto.SalesOrderDate?.Date;
                order.ProductionDate = dto.ProductionDate.Date;

                var incomingIds = dto.Items.Where(i => i.Id > 0).Select(i => i.Id).ToHashSet();
                var toRemove = order.Items.Where(i => !incomingIds.Contains(i.Id)).ToList();
                foreach (var rm in toRemove) order.Items.Remove(rm);

                foreach (var itemDto in dto.Items)
                {
                    if (itemDto.Id > 0)
                    {
                        var existing = order.Items.FirstOrDefault(i => i.Id == itemDto.Id);
                        if (existing != null)
                        {
                            existing.ProductCode = itemDto.ProductCode ?? "";
                            existing.ProductName = itemDto.ProductName ?? "";
                            existing.Unit = itemDto.Unit ?? "";
                            existing.Quantity = itemDto.Quantity;
                            existing.ColorCode = itemDto.ColorCode ?? "";
                            existing.ProductionDurationHours = itemDto.ProductionDurationHours;
                        }
                    }
                    else
                    {
                        order.Items.Add(new OperationOrderItem
                        {
                            ProductCode = itemDto.ProductCode ?? "",
                            ProductName = itemDto.ProductName ?? "",
                            Unit = itemDto.Unit ?? "",
                            Quantity = itemDto.Quantity,
                            ProductionDurationHours = itemDto.ProductionDurationHours,
                            ColorCode = itemDto.ColorCode ?? ""
                        });
                    }
                }
            }
            else
            {
                int nextNumber;

                if (dto.RequestedOrderNumber.HasValue && dto.RequestedOrderNumber.Value > 0)
                {
                    var taken = await _context.OperationOrders.AnyAsync(o => o.OrderNumber == dto.RequestedOrderNumber.Value);
                    if (taken)
                        return Conflict(new { success = false, data = $"رقم الأمر {dto.RequestedOrderNumber.Value} مستخدم بالفعل لأمر آخر / Order number {dto.RequestedOrderNumber.Value} is already in use" });

                    nextNumber = dto.RequestedOrderNumber.Value;
                }
                else
                {
                    nextNumber = await _context.OperationOrders.AnyAsync()
                        ? await _context.OperationOrders.MaxAsync(o => o.OrderNumber) + 1
                        : 1;
                }

                order = new OperationOrders
                {
                    OrderNumber = nextNumber,
                    CustomerId = dto.CustomerId,
                    CustomerName = dto.CustomerName ?? "",
                    SalesOrderDate = dto.SalesOrderDate?.Date,
                    ProductionDate = dto.ProductionDate.Date,
                    IsClosed = false,
                    Items = dto.Items.Select(i => new OperationOrderItem
                    {
                        ProductCode = i.ProductCode ?? "",
                        ProductName = i.ProductName ?? "",
                        Unit = i.Unit ?? "",
                        Quantity = i.Quantity,
                        ProductionDurationHours = i.ProductionDurationHours,
                        ColorCode = i.ColorCode ?? ""
                    }).ToList()
                };

                _context.OperationOrders.Add(order);
            }

            await _context.SaveChangesAsync();
            return Ok(order);
        }

        // ====== الإغلاق التام ======
        [HttpPost("{orderNumber:int}/close")]
        public async Task<IActionResult> CloseOrder(int orderNumber)
        {
            var order = await _context.OperationOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
                return NotFound(new { success = false, data = "أمر التشغيل غير موجود / Operation order not found" });

            if (order.IsClosed)
                return Conflict(new { success = false, data = "الأمر مقفول بالفعل / Order already closed" });

            if (order.Items.Count == 0)
                return BadRequest(new { success = false, data = "لا يمكن إغلاق أمر بدون بنود / Cannot close an order with no items" });

            var finalProducts = await _context.FinalProducts
                .Include(fp => fp.Components)
                .Include(fp => fp.IndirectCosts)
                .ToListAsync();

            var existingCost = await _context.OperationCosts
                .Include(oc => oc.Items)
                .FirstOrDefaultAsync(oc => oc.OperationOrderId == order.Id);

            var op = existingCost ?? new OperationCost
            {
                OperationOrderId = order.Id,
                OrderNumber = order.OrderNumber,
                Items = new List<OperationCostItem>()
            };

            op.OrderDate = order.ProductionDate;
            op.OrderStatus = "مكتمل";

            var newItems = new List<OperationCostItem>();

            foreach (var oi in order.Items)
            {
                var fp = finalProducts.FirstOrDefault(f => f.Code == oi.ProductCode);
                decimal qty = oi.Quantity;

                decimal materialsCost = fp?.Components.Sum(c => (decimal)c.UnitCost) * qty ?? 0m;
                decimal wagesCost = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsWages(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                decimal extraCost = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsExtraOperating(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                decimal salesCost = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsSalesMarketing(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                decimal adminCost = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsAdmin(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;

                decimal totalOp = materialsCost + wagesCost + extraCost;
                decimal totalAll = totalOp + salesCost + adminCost;

                var existingItem = op.Items.FirstOrDefault(x => x.ProductCode == oi.ProductCode && x.ProductName == oi.ProductName);

                newItems.Add(new OperationCostItem
                {
                    Id = existingItem?.Id ?? 0,
                    ProductCode = oi.ProductCode,
                    ProductName = oi.ProductName,
                    Quantity = qty,
                    MaterialsCost = materialsCost,
                    WagesCost = wagesCost,
                    AdditionalOperatingCost = extraCost,
                    TotalOperatingCost = totalOp,
                    SalesMarketingCost = salesCost,
                    AdminCost = adminCost,
                    TotalProductCost = totalAll,
                    Status = existingItem?.Status ?? "مكتمل"
                });
            }

            op.Items = newItems;

            if (existingCost == null)
                _context.OperationCosts.Add(op);

            order.IsClosed = true;
            order.ClosedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await ApplyLiveProductNames(order);
            return Ok(order);
        }

        // DELETE /api/OperationOrder/5
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var order = await _context.OperationOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null)
                return NotFound(new { success = false, data = "أمر التشغيل غير موجود / Operation order not found" });

            if (order.IsClosed)
                return Conflict(new { success = false, data = "لا يمكن حذف أمر مقفول / Cannot delete a closed order" });

            _context.OperationOrders.Remove(order);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}