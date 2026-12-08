using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OperationCostReportController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        public OperationCostReportController(InventoryDbContext context)
            => _context = context;

        // GET /api/OperationCostReport/report/{orderNumber}
        // ✅ المصدر حصريًا أمر الإنتاج (OperationOrders) - مفيش أي fallback لأمر البيع.
        // بيظهر بمجرد حفظ الأمر (مش لازم يتقفل). لو مقفول: بيرجع الأرقام المجمّدة وقت الإغلاق.
        // لو لسه مفتوح: بيرجع حساب حي بأسعار الفاينل برودكت الحالية.
        // اسم المنتج دايمًا لايف من الفاينل برودكت بالكود بغض النظر عن حالة الإغلاق.
        [HttpGet("report/{orderNumber}")]
        public async Task<ActionResult<OperationCostReportDto>> GetReport(int orderNumber)
        {
            var order = await _context.OperationOrders
                .Include(o => o.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);

            if (order == null)
                return NotFound($"لا يوجد أمر إنتاج بالرقم {orderNumber} / No production order #{orderNumber} exists.");

            var finalProducts = await _context.FinalProducts
                .Include(fp => fp.Components)
                .Include(fp => fp.IndirectCosts)
                .AsNoTracking()
                .ToListAsync();

            var nameByCode = ProductNameResolver.BuildNameMap(finalProducts);

            List<OperationCostReportItemDto> itemDtos;

            if (order.IsClosed)
            {
                var op = await _context.OperationCosts
                    .Include(o => o.Items)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.OperationOrderId == order.Id);

                if (op == null)
                    return NotFound($"الأمر {orderNumber} مقفول لكن لا توجد بيانات تكلفة محفوظة له / Order #{orderNumber} is closed but has no saved cost snapshot.");

                // ✅ مفيش دوبليكيت من الأساس: كل بند اتضاف مرة واحدة بكوده الصريح وقت إدخال أمر الإنتاج
                // التكلفة تظل مجمّدة كما كانت وقت إغلاق الأمر، لكن الإيراد التقديري يُحسب من التسعير المبدئي الحالي للمنتج التام.
                itemDtos = op.Items.Select((i, idx) =>
                {
                    var fp = finalProducts.FirstOrDefault(f => f.Code == i.ProductCode);
                    var orderItem = order.Items.FirstOrDefault(oi => oi.ProductCode == i.ProductCode);
                    decimal qty = orderItem?.Quantity ?? i.Quantity;
                    decimal estimatedRevenue = qty * Convert.ToDecimal(fp?.InitialPrice ?? 0);
                    decimal totalCost = i.TotalProductCost;

                    return new OperationCostReportItemDto
                    {
                        Serial = idx + 1,
                        ProductCode = i.ProductCode,
                        ProductName = ProductNameResolver.Resolve(nameByCode, i.ProductCode, i.ProductName),
                        DirectCost = i.MaterialsCost,
                        IndirectCost = i.WagesCost + i.AdditionalOperatingCost,
                        PeriodCost = i.SalesMarketingCost + i.AdminCost,
                        TotalCost = totalCost,
                        EstimatedRevenue = estimatedRevenue,
                        EstimatedNetProfit = estimatedRevenue - totalCost
                    };
                }).ToList();
            }
            else
            {
                itemDtos = order.Items.Select((oi, idx) =>
                {
                    var fp = finalProducts.FirstOrDefault(f => f.Code == oi.ProductCode);
                    decimal qty = oi.Quantity;

                    decimal direct = fp?.Components.Sum(c => (decimal)c.UnitCost) * qty ?? 0m;
                    decimal wages = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsWages(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                    decimal extra = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsExtraOperating(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                    decimal sales = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsSalesMarketing(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;
                    decimal admin = fp?.IndirectCosts.Where(ic => OperationCostClassification.IsAdmin(ic.MainClassification)).Sum(ic => (decimal)ic.UnitCost) * qty ?? 0m;

                    decimal indirect = wages + extra;
                    decimal period = sales + admin;
                    decimal totalCost = direct + indirect + period;
                    decimal estimatedRevenue = qty * Convert.ToDecimal(fp?.InitialPrice ?? 0);

                    return new OperationCostReportItemDto
                    {
                        Serial = idx + 1,
                        ProductCode = oi.ProductCode,
                        ProductName = ProductNameResolver.Resolve(nameByCode, oi.ProductCode, oi.ProductName),
                        DirectCost = direct,
                        IndirectCost = indirect,
                        PeriodCost = period,
                        TotalCost = totalCost,
                        EstimatedRevenue = estimatedRevenue,
                        EstimatedNetProfit = estimatedRevenue - totalCost
                    };
                }).ToList();
            }

            var report = new OperationCostReportDto
            {
                OrderNumber = order.OrderNumber,
                OrderDate = order.ProductionDate,
                Items = itemDtos,
                TotalDirectCost = itemDtos.Sum(x => x.DirectCost),
                TotalIndirectCost = itemDtos.Sum(x => x.IndirectCost),
                TotalPeriodCost = itemDtos.Sum(x => x.PeriodCost),
                TotalCost = itemDtos.Sum(x => x.TotalCost),
                TotalEstimatedRevenue = itemDtos.Sum(x => x.EstimatedRevenue),
                TotalEstimatedNetProfit = itemDtos.Sum(x => x.EstimatedNetProfit)
            };

            return Ok(report);
        }
    }
}