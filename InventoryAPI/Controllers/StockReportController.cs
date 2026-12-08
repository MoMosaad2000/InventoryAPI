// Controllers/StockReportController.cs
using InventoryAPI.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class StockReportController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public StockReportController(InventoryDbContext context)
        {
            _context = context;
        }

        private static bool IsOpeningBalance(string? operatingOrder)
        {
            var value = (operatingOrder ?? string.Empty).Trim().ToLowerInvariant();
            return value.Contains("opening")
                || value.Contains("opening balance")
                || value.Contains("رصيد افتتاحي")
                || value.Contains("افتتاحي");
        }

        [HttpGet]
        public async Task<IActionResult> GetReport(
            DateTime startDate,
            DateTime endDate,
            int? productId,
            string? colorCode = null)
        {
            var suppliersDict = await _context.Suppliers
                .AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x.Name);

            var warehousesDict = await _context.Warehouses
                .AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x.Name);

            var customersDict = await _context.Customers
                .AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x.Name);

            // ===================== 1) الإضافات: مورد -> مخزن =====================
            var ins = await _context.StockInVoucherItems
                .AsNoTracking()
                .Include(i => i.StockInVoucher)
                .Where(i =>
                    i.StockInVoucher != null &&
                    i.StockInVoucher.TransferDate.Date >= startDate.Date &&
                    i.StockInVoucher.TransferDate.Date <= endDate.Date &&
                    (!productId.HasValue || i.ProductId == productId.Value) &&
                    (string.IsNullOrEmpty(colorCode) || i.ColorCode == colorCode)
                )
                .Select(i => new
                {
                    Date = i.StockInVoucher!.TransferDate,
                    Qty = i.Quantity,
                    Price = i.Price,
                    i.SupplierId,
                    i.WarehouseId,
                    OperatingOrder = i.StockInVoucher!.OperatingOrder,
                    // ✅ لم تكن مضافة أبدًا: رقم السند + كود واسم الصنف
                    SequenceNumber = i.StockInVoucher!.SequenceNumber,
                    ItemCode = i.ItemCode,
                    ItemName = i.ItemName
                })
                .ToListAsync();

            var insMapped = ins.Select(r =>
            {
                var isOpening = IsOpeningBalance(r.OperatingOrder);

                return new RowShape
                {
                    Date = r.Date,
                    Type = isOpening ? "opening" : "in",
                    Qty = r.Qty,
                    Price = r.Price,
                    From = r.SupplierId.HasValue && suppliersDict.TryGetValue(r.SupplierId.Value, out var supplierName) ? supplierName : "مورد",
                    To = warehousesDict.TryGetValue(r.WarehouseId, out var warehouseName) ? warehouseName : "مخزن",
                    OperatingOrder = r.OperatingOrder ?? string.Empty,
                    SequenceNumber = r.SequenceNumber.ToString(),
                    ProductCode = r.ItemCode ?? string.Empty,
                    ProductName = r.ItemName ?? string.Empty
                };
            }).ToList();

            // ===================== 2) الصرف: مخزن -> عميل =====================
            // ProductId بقى Nullable لأن سند الصرف ممكن يصرف FinalProduct.
            // لذلك بنقارن بـ Value فقط لما ProductId موجود.
            var outs = await _context.StockOutVoucherItems
                .AsNoTracking()
                .Include(i => i.StockOutVoucher)
                .Where(i =>
                    i.StockOutVoucher != null &&
                    i.StockOutVoucher.TransferDate.Date >= startDate.Date &&
                    i.StockOutVoucher.TransferDate.Date <= endDate.Date &&
                    (!productId.HasValue || (i.ProductId.HasValue && i.ProductId.Value == productId.Value)) &&
                    (string.IsNullOrEmpty(colorCode) || i.ColorCode == colorCode)
                )
                .Select(i => new
                {
                    Date = i.StockOutVoucher!.TransferDate,
                    Qty = i.Quantity,
                    Price = i.Price,
                    i.WarehouseId,
                    CustomerId = i.StockOutVoucher!.CustomerId,
                    OperatingOrder = i.StockOutVoucher!.OperatingOrder,
                    // ✅ سند الصرف مفيهوش عمود تسلسلي مخصص، فبنستخدم رقم السند الداخلي (Id)
                    SequenceNumber = i.StockOutVoucher!.Id,
                    ProductCode = i.ProductCode,
                    ProductName = i.ProductName
                })
                .ToListAsync();

            var outsMapped = outs.Select(r => new RowShape
            {
                Date = r.Date,
                Type = "out",
                Qty = r.Qty,
                Price = r.Price,
                From = warehousesDict.TryGetValue(r.WarehouseId, out var warehouseName) ? warehouseName : "مخزن",
                To = r.CustomerId.HasValue && customersDict.TryGetValue(r.CustomerId.Value, out var customerName) ? customerName : "عميل",
                OperatingOrder = r.OperatingOrder ?? string.Empty,
                SequenceNumber = r.SequenceNumber.ToString(),
                ProductCode = r.ProductCode ?? string.Empty,
                ProductName = r.ProductName ?? string.Empty
            }).ToList();

            // ===================== 3) التحويلات: مخزن -> مخزن =====================
            var xfers = await _context.StockTransferItems
                .AsNoTracking()
                .Include(i => i.StockTransfer)
                .Where(i =>
                    i.StockTransfer != null &&
                    i.StockTransfer.TransferDate.Date >= startDate.Date &&
                    i.StockTransfer.TransferDate.Date <= endDate.Date &&
                    (!productId.HasValue || i.ProductId == productId.Value) &&
                    (string.IsNullOrEmpty(colorCode) || i.ColorCode == colorCode)
                )
                .Select(i => new
                {
                    Date = i.StockTransfer!.TransferDate,
                    Qty = i.Quantity,
                    Price = i.Price,
                    FromWarehouseId = i.StockTransfer!.FromWarehouseId,
                    ToWarehouseId = i.StockTransfer!.ToWarehouseId,
                    OperatingOrder = i.StockTransfer!.OperatingOrder,
                    // ✅ نفس الحال: مفيش عمود تسلسلي مخصص للتحويل، فبنستخدم Id السند
                    SequenceNumber = i.StockTransfer!.Id,
                    ItemCode = i.ItemCode,
                    ItemName = i.ItemName
                })
                .ToListAsync();

            var xfersMapped = xfers.Select(r => new RowShape
            {
                Date = r.Date,
                Type = "xfer",
                Qty = r.Qty,
                Price = r.Price,
                From = warehousesDict.TryGetValue(r.FromWarehouseId, out var fromWarehouse) ? fromWarehouse : "مخزن",
                To = warehousesDict.TryGetValue(r.ToWarehouseId, out var toWarehouse) ? toWarehouse : "مخزن",
                OperatingOrder = r.OperatingOrder ?? string.Empty,
                SequenceNumber = r.SequenceNumber.ToString(),
                ProductCode = r.ItemCode ?? string.Empty,
                ProductName = r.ItemName ?? string.Empty
            }).ToList();

            // ===================== 4) الرصيد الافتتاحي قبل الفترة =====================
            var beIns = await _context.StockInVoucherItems
                .AsNoTracking()
                .Include(i => i.StockInVoucher)
                .Where(i =>
                    i.StockInVoucher != null &&
                    i.StockInVoucher.TransferDate < startDate &&
                    (!productId.HasValue || i.ProductId == productId.Value) &&
                    (string.IsNullOrEmpty(colorCode) || i.ColorCode == colorCode)
                )
                .ToListAsync();

            var beOuts = await _context.StockOutVoucherItems
                .AsNoTracking()
                .Include(i => i.StockOutVoucher)
                .Where(i =>
                    i.StockOutVoucher != null &&
                    i.StockOutVoucher.TransferDate < startDate &&
                    (!productId.HasValue || (i.ProductId.HasValue && i.ProductId.Value == productId.Value)) &&
                    (string.IsNullOrEmpty(colorCode) || i.ColorCode == colorCode)
                )
                .ToListAsync();

            decimal openingQty = beIns.Sum(i => Convert.ToDecimal(i.Quantity)) - beOuts.Sum(i => i.Quantity);
            decimal openingCost = beIns.Sum(i => Convert.ToDecimal(i.Quantity) * i.Price) - beOuts.Sum(i => i.Quantity * i.Price);

            // ===================== 5) دمج وترتيب =====================
            var unified = insMapped
                .Concat(outsMapped)
                .Concat(xfersMapped)
                .OrderBy(x => x.Date)
                .ToList();

            // ===================== 6) جري الرصيد =====================
            var rows = new List<StockReportRow>();
            decimal runningQty = openingQty;
            decimal runningCost = openingCost;

            if (openingQty != 0 || openingCost != 0)
            {
                rows.Add(new StockReportRow
                {
                    TransferDate = startDate.Date,
                    VoucherType = "رصيد افتتاحي",
                    From = "رصيد افتتاحي",
                    To = "المخزن",
                    OperatingOrder = "رصيد افتتاحي قبل الفترة",
                    SequenceNumber = "-",
                    // لو التقرير مفلتر على صنف واحد، بنعرض كوده/اسمه من أول حركة إضافة سابقة له كمرجع
                    ProductCode = beIns.Select(i => i.ItemCode).FirstOrDefault(c => !string.IsNullOrWhiteSpace(c)) ?? "",
                    ProductName = beIns.Select(i => i.ItemName).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)) ?? "",
                    Quantity = openingQty,
                    UnitPrice = openingQty == 0 ? 0 : Math.Round(openingCost / openingQty, 2),
                    TotalCost = openingCost,
                    BalanceQty = runningQty,
                    BalanceCost = runningCost
                });
            }

            foreach (var r in unified)
            {
                decimal unitPrice = r.Type == "xfer" ? 0m : r.Price;
                decimal totalCost = unitPrice * r.Qty;

                if (r.Type == "in" || r.Type == "opening")
                {
                    runningQty += r.Qty;
                    runningCost += totalCost;
                }
                else if (r.Type == "out")
                {
                    runningQty -= r.Qty;
                    runningCost -= totalCost;
                }

                rows.Add(new StockReportRow
                {
                    TransferDate = r.Date,
                    VoucherType = r.Type == "opening" ? "رصيد افتتاحي"
                        : r.Type == "in" ? "سند إضافة"
                        : r.Type == "out" ? "سند صرف"
                        : "تحويل مخزني",
                    From = r.From,
                    To = r.To,
                    OperatingOrder = r.OperatingOrder,
                    SequenceNumber = r.SequenceNumber,
                    ProductCode = r.ProductCode,
                    ProductName = r.ProductName,
                    Quantity = r.Qty,
                    UnitPrice = unitPrice,
                    TotalCost = totalCost,
                    BalanceQty = runningQty,
                    BalanceCost = runningCost
                });
            }

            var totalInQty = rows.Where(x => x.VoucherType == "سند إضافة" || x.VoucherType == "رصيد افتتاحي").Sum(x => x.Quantity);
            var totalInCost = rows.Where(x => x.VoucherType == "سند إضافة" || x.VoucherType == "رصيد افتتاحي").Sum(x => x.TotalCost);
            var totalOutQty = rows.Where(x => x.VoucherType == "سند صرف").Sum(x => x.Quantity);
            var totalOutCost = rows.Where(x => x.VoucherType == "سند صرف").Sum(x => x.TotalCost);

            return Ok(new
            {
                Opening = new { Quantity = openingQty, Cost = openingCost },
                Totals = new
                {
                    InQuantity = totalInQty,
                    InCost = totalInCost,
                    OutQuantity = totalOutQty,
                    OutCost = totalOutCost,
                    BalanceQuantity = runningQty,
                    BalanceCost = runningCost
                },
                Data = rows
            });
        }

        private class RowShape
        {
            public DateTime Date { get; set; }
            public string Type { get; set; } = "";
            public decimal Qty { get; set; }
            public decimal Price { get; set; }
            public string From { get; set; } = "";
            public string To { get; set; } = "";
            public string OperatingOrder { get; set; } = "";
            // ✅ الحقول اللي كانت ناقصة تمامًا
            public string SequenceNumber { get; set; } = "";
            public string ProductCode { get; set; } = "";
            public string ProductName { get; set; } = "";
        }
    }

    public class StockReportRow
    {
        public DateTime TransferDate { get; set; }
        public string VoucherType { get; set; } = "";
        public string From { get; set; } = "";
        public string To { get; set; } = "";
        public string OperatingOrder { get; set; } = "";
        // ✅ الحقول اللي كانت ناقصة تمامًا - دي أصل مشكلة الأعمدة الفاضية
        public string SequenceNumber { get; set; } = "";
        public string ProductCode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal TotalCost { get; set; }
        public decimal BalanceQty { get; set; }
        public decimal BalanceCost { get; set; }
    }
}