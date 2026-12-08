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
    public class OperationTotalCostReportController : ControllerBase
    {
        private readonly InventoryDbContext _context;
        public OperationTotalCostReportController(InventoryDbContext context)
            => _context = context;

        // GET /api/OperationTotalCostReport/aggregate
        // ✅ بيجمع كل أوامر الإنتاج المحفوظة (سواء مقفولة أو لسه شغالة) في المدى الزمني ده،
        // مصدرها حصريًا OperationOrders. المقفول بيظهر بالأرقام المجمّدة، والمفتوح بحساب حي.
        [HttpGet("aggregate")]
        public async Task<ActionResult<OperationCostAggregateDto>> GetAggregate(
            [FromQuery] DateTime from,
            [FromQuery] DateTime to,
            [FromQuery] string status = "الكل")
        {
            var normalized = NormalizeStatus(status);

            var orders = await _context.OperationOrders
                .Include(o => o.Items)
                .Where(o => o.ProductionDate.Date >= from.Date && o.ProductionDate.Date <= to.Date)
                .ToListAsync();

            var orderIds = orders.Select(o => o.Id).ToList();

            var costs = await _context.OperationCosts
                .Include(oc => oc.Items)
                .Where(oc => orderIds.Contains(oc.OperationOrderId))
                .ToListAsync();

            var finalProducts = await _context.FinalProducts
                .Include(fp => fp.Components)
                .Include(fp => fp.IndirectCosts)
                .ToListAsync();

            var rows = new List<OperationCostAggregateItemDto>();

            foreach (var order in orders.OrderBy(o => o.OrderNumber))
            {
                var cost = costs.FirstOrDefault(c => c.OperationOrderId == order.Id);
                var orderStatus = (cost?.OrderStatus ?? "غير مكتمل").Trim();

                if (normalized != "الكل" && orderStatus != normalized)
                    continue;

                decimal direct, indirect, period;

                // الإيراد التقديري = كمية كل منتج في أمر الإنتاج × التسعير المبدئي للمنتج التام.
                decimal estimatedRevenue = order.Items.Sum(oi =>
                {
                    var fp = finalProducts.FirstOrDefault(f => f.Code == oi.ProductCode);
                    return fp == null
                        ? 0m
                        : (decimal)oi.Quantity * Convert.ToDecimal(fp.InitialPrice);
                });

                if (order.IsClosed && cost != null)
                {
                    direct = cost.Items.Sum(i => i.MaterialsCost);
                    indirect = cost.Items.Sum(i => i.WagesCost + i.AdditionalOperatingCost);
                    period = cost.Items.Sum(i => i.SalesMarketingCost + i.AdminCost);
                }
                else
                {
                    direct = 0m; indirect = 0m; period = 0m;
                    foreach (var oi in order.Items)
                    {
                        var fp = finalProducts.FirstOrDefault(f => f.Code == oi.ProductCode);
                        if (fp == null) continue;

                        var qty = (decimal)oi.Quantity;
                        direct += fp.Components.Sum(c => (decimal)c.UnitCost) * qty;

                        var wages = fp.IndirectCosts.Where(ic => OperationCostClassification.IsWages(ic.MainClassification)).Sum(ic => ic.UnitCost);
                        var extra = fp.IndirectCosts.Where(ic => OperationCostClassification.IsExtraOperating(ic.MainClassification)).Sum(ic => ic.UnitCost);
                        indirect += (decimal)(wages + extra) * qty;

                        var sales = fp.IndirectCosts.Where(ic => OperationCostClassification.IsSalesMarketing(ic.MainClassification)).Sum(ic => ic.UnitCost);
                        var admin = fp.IndirectCosts.Where(ic => OperationCostClassification.IsAdmin(ic.MainClassification)).Sum(ic => ic.UnitCost);
                        period += (decimal)(sales + admin) * qty;
                    }
                }

                decimal totalCost = direct + indirect + period;

                rows.Add(new OperationCostAggregateItemDto
                {
                    Serial = rows.Count + 1,
                    OrderNumber = order.OrderNumber,
                    OrderDate = order.ProductionDate,
                    DirectCost = direct,
                    IndirectCost = indirect,
                    PeriodCost = period,
                    TotalCost = totalCost,
                    EstimatedRevenue = estimatedRevenue,
                    EstimatedNetProfit = estimatedRevenue - totalCost
                });
            }

            var dto = new OperationCostAggregateDto
            {
                FromDate = from,
                ToDate = to,
                Status = normalized,
                Items = rows,
                TotalDirectCost = rows.Sum(r => r.DirectCost),
                TotalIndirectCost = rows.Sum(r => r.IndirectCost),
                TotalPeriodCost = rows.Sum(r => r.PeriodCost),
                TotalCost = rows.Sum(r => r.TotalCost),
                TotalEstimatedRevenue = rows.Sum(r => r.EstimatedRevenue),
                TotalEstimatedNetProfit = rows.Sum(r => r.EstimatedNetProfit)
            };

            return Ok(dto);
        }

        private static string NormalizeStatus(string status)
        {
            var s = (status ?? "الكل").Trim().ToLowerInvariant();

            if (s == "completed" || s == "done" || s == "complete" || s == "مكتمل")
                return "مكتمل";
            if (s == "pending" || s == "incomplete" || s == "notcompleted" || s == "غير مكتمل" || s == "غيرمكتمل")
                return "غير مكتمل";
            return "الكل";
        }
    }
}