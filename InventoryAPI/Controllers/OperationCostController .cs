// Controllers/OperationCostController.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;
using InventoryAPI.Data;
using InventoryAPI.Models;

[ApiController]
[Route("api/[controller]")]
public class OperationCostController : ControllerBase
{
    private readonly InventoryDbContext _context;
    public OperationCostController(InventoryDbContext context)
    {
        _context = context;
    }

    // GET /api/OperationCost/preview/{orderNumber}
    // ✅ المصدر بقى أمر الإنتاج المحفوظ (OperationOrders) مش أمر البيع.
    // لو الأمر مقفول: بيرجع النسخة المجمّدة زي ما هي بالظبط (مفيش أي إعادة حساب).
    // لو لسه مفتوح: حساب حي بأسعار الفاينل برودكت الحالية (مجرد متابعة، مش نهائي).
    [HttpGet("preview/{orderNumber}")]
    public async Task<IActionResult> Preview(int orderNumber)
    {
        var order = await _context.OperationOrders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

        if (order == null)
            return NotFound(new { success = false, data = "لا يوجد أمر إنتاج محفوظ بهذا الرقم / No saved production order with this number" });

        if (order.IsClosed)
        {
            var frozen = await _context.OperationCosts
                .Include(oc => oc.Items)
                .FirstOrDefaultAsync(oc => oc.OperationOrderId == order.Id);

            if (frozen == null)
                return NotFound(new { success = false, data = "الأمر مقفول لكن لا توجد بيانات تكلفة محفوظة / Order is closed but no cost snapshot found" });

            var closedNameByCode = ProductNameResolver.BuildNameMap(await _context.FinalProducts.AsNoTracking().ToListAsync());

            return Ok(new
            {
                orderNumber = order.OrderNumber,
                orderDate = order.ProductionDate,
                orderStatus = frozen.OrderStatus,
                isClosed = true,
                items = frozen.Items.Select(i => new
                {
                    i.Id,
                    i.ProductCode,
                    ProductName = ProductNameResolver.Resolve(closedNameByCode, i.ProductCode, i.ProductName),
                    i.Quantity,
                    i.MaterialsCost,
                    i.WagesCost,
                    i.AdditionalOperatingCost,
                    i.TotalOperatingCost,
                    i.SalesMarketingCost,
                    i.AdminCost,
                    i.TotalProductCost,
                    i.Status
                })
            });
        }

        var existingCost = await _context.OperationCosts
            .Include(oc => oc.Items)
            .FirstOrDefaultAsync(oc => oc.OperationOrderId == order.Id);

        var finalProducts = await _context.FinalProducts
            .Include(fp => fp.Components)
            .Include(fp => fp.IndirectCosts)
            .ToListAsync();

        var items = order.Items.Select(oi =>
        {
            // ✅ مطابقة دقيقة بالكود فقط - مفيش OR غامض بين الكود والاسم يسبب تكرار/فقد بنود
            var fp = finalProducts.FirstOrDefault(f => f.Code == oi.ProductCode);
            if (fp == null) return null;

            decimal qty = oi.Quantity;

            decimal materialsCost = fp.Components.Sum(c => (decimal)c.UnitCost) * qty;
            decimal wagesCost = fp.IndirectCosts.Where(ic => OperationCostClassification.IsWages(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty;
            decimal extraCost = fp.IndirectCosts.Where(ic => OperationCostClassification.IsExtraOperating(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty;
            decimal salesCost = fp.IndirectCosts.Where(ic => OperationCostClassification.IsSalesMarketing(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty;
            decimal adminCost = fp.IndirectCosts.Where(ic => OperationCostClassification.IsAdmin(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty;

            decimal totalOp = materialsCost + wagesCost + extraCost;
            decimal totalAll = totalOp + salesCost + adminCost;

            var existingItem = existingCost?.Items
                .FirstOrDefault(x => x.ProductCode == oi.ProductCode && x.ProductName == oi.ProductName);

            return new
            {
                id = existingItem?.Id ?? 0,
                productCode = oi.ProductCode,
                productName = fp.Name, // ✅ اسم للعرض فقط، لايف من الفاينل برودكت
                quantity = qty,
                materialsCost,
                wagesCost,
                additionalOperatingCost = extraCost,
                totalOperatingCost = totalOp,
                salesMarketingCost = salesCost,
                adminCost,
                totalProductCost = totalAll,
                status = existingItem?.Status ?? "غير مكتمل"
            };
        })
        .Where(i => i != null)
        .ToList();

        return Ok(new
        {
            orderNumber = order.OrderNumber,
            orderDate = order.ProductionDate,
            orderStatus = existingCost?.OrderStatus ?? "غير مكتمل",
            isClosed = false,
            items
        });
    }

    // PUT /api/OperationCost/{orderNumber}
    // متابعة حالة البنود أثناء التنفيذ - ممنوع تمامًا بعد إغلاق الأمر.
    // ✅ التقارير بتقرا حالة البنود دي مباشرة أول ما تتحفظ (مش لازم غلق نهائي)،
    // بس الأرقام (التكلفة) بتفضل حية لحد لحظة الإغلاق اللي بتجمّدها نهائيًا.
    [HttpPut("{orderNumber}")]
    public async Task<IActionResult> UpdateStatus(int orderNumber, [FromBody] UpdateOperationCostStatusDto dto)
    {
        var order = await _context.OperationOrders
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

        if (order == null)
            return NotFound(new { success = false, data = "أمر الإنتاج غير موجود / Production order not found" });

        if (order.IsClosed)
            return Conflict(new { success = false, data = "الأمر مقفول نهائيًا ولا يمكن تعديل حالته / Order is closed and cannot be modified" });

        var op = await _context.OperationCosts
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OperationOrderId == order.Id);

        if (op == null)
        {
            op = new OperationCost
            {
                OperationOrderId = order.Id,
                OrderNumber = order.OrderNumber,
                OrderDate = order.ProductionDate,
                OrderStatus = dto.OrderStatus,
                Items = new System.Collections.Generic.List<OperationCostItem>()
            };
            _context.OperationCosts.Add(op);
        }
        else
        {
            op.OrderStatus = dto.OrderStatus;
        }

        foreach (var itemDto in dto.Items ?? new System.Collections.Generic.List<UpdateCostItemStatusDto>())
        {
            var existing = op.Items.FirstOrDefault(i => i.ProductCode == itemDto.ProductCode && i.ProductName == itemDto.ProductName);
            if (existing != null)
            {
                existing.Status = itemDto.Status;
            }
        }

        await _context.SaveChangesAsync();
        return NoContent();
    }
}