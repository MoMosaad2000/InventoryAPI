using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Mime;

namespace InventoryAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class MaterialIssuesController : ControllerBase
    {
        private readonly InventoryDbContext _db;

        public MaterialIssuesController(InventoryDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var list = await _db.MaterialIssues
                .AsNoTracking()
                .Include(x => x.Lines)
                .OrderByDescending(x => x.Id)
                .ToListAsync();

            return Ok(list.Select(MapToResponseDto).ToList());
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var mi = await _db.MaterialIssues
                .AsNoTracking()
                .Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (mi == null) return NotFound("Material Issue not found");
            return Ok(MapToResponseDto(mi));
        }

        [HttpGet("next-number")]
        public async Task<IActionResult> GetNextNumber()
        {
            var lastId = await _db.MaterialIssues
                .AsNoTracking()
                .OrderByDescending(x => x.Id)
                .Select(x => x.Id)
                .FirstOrDefaultAsync();

            return Ok(new { nextNumber = lastId + 1 });
        }

        [HttpGet("{id:int}/storekeeper-signature")]
        public async Task<IActionResult> GetStoreKeeperSignature(int id)
        {
            var mi = await _db.MaterialIssues.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (mi == null) return NotFound();
            if (mi.StoreKeeperSignature == null || mi.StoreKeeperSignature.Length == 0) return NoContent();

            var mime = string.IsNullOrWhiteSpace(mi.StoreKeeperSignatureMimeType)
                ? MediaTypeNames.Image.Png
                : mi.StoreKeeperSignatureMimeType;

            return File(mi.StoreKeeperSignature, mime);
        }

        [HttpGet("{id:int}/requester-signature")]
        public async Task<IActionResult> GetRequesterSignature(int id)
        {
            var mi = await _db.MaterialIssues.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (mi == null) return NotFound();
            if (mi.RequesterSignature == null || mi.RequesterSignature.Length == 0) return NoContent();

            var mime = string.IsNullOrWhiteSpace(mi.RequesterSignatureMimeType)
                ? MediaTypeNames.Image.Png
                : mi.RequesterSignatureMimeType;

            return File(mi.RequesterSignature, mime);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] MaterialIssueCreateDto dto)
        {
            if (dto == null) return BadRequest("Invalid payload");
            if (dto.FromWarehouseId <= 0) return BadRequest("fromWarehouseId is required");
            if (dto.Lines == null || dto.Lines.Count == 0) return BadRequest("At least one line is required");

            var destinationType = NormalizeDestinationType(dto.DestinationType);

            if (destinationType == "Warehouse")
            {
                if (!dto.ToWarehouseId.HasValue || dto.ToWarehouseId.Value <= 0)
                    return BadRequest("toWarehouseId is required");

                if (dto.FromWarehouseId == dto.ToWarehouseId.Value)
                    return BadRequest("fromWarehouseId and toWarehouseId cannot be the same");
            }
            else if (destinationType == "Customer")
            {
                if (!dto.CustomerId.HasValue || dto.CustomerId.Value <= 0)
                    return BadRequest("customerId is required");
            }
            else
            {
                return BadRequest("destinationType must be Warehouse or Customer");
            }

            byte[]? storeKeeperBytes = null;
            string? storeKeeperMime = null;
            if (!string.IsNullOrWhiteSpace(dto.StoreKeeperSignatureBase64))
            {
                if (!TryParseDataUrl(dto.StoreKeeperSignatureBase64!, out storeKeeperBytes, out storeKeeperMime))
                    return BadRequest("Invalid storeKeeperSignatureBase64");
            }

            byte[]? requesterBytes = null;
            string? requesterMime = null;
            if (!string.IsNullOrWhiteSpace(dto.RequesterSignatureBase64))
            {
                if (!TryParseDataUrl(dto.RequesterSignatureBase64!, out requesterBytes, out requesterMime))
                    return BadRequest("Invalid requesterSignatureBase64");
            }

            var customerName = dto.CustomerName;
            if (destinationType == "Customer" && dto.CustomerId.HasValue)
            {
                customerName = await _db.Customers
                    .AsNoTracking()
                    .Where(c => c.Id == dto.CustomerId.Value)
                    .Select(c => c.Name)
                    .FirstOrDefaultAsync() ?? customerName;
            }

            var mi = new MaterialIssue
            {
                CreatedAt = DateTime.Now,
                OperatingOrderNumber = dto.OperatingOrderNumber,
                FromWarehouseId = dto.FromWarehouseId,
                ToWarehouseId = destinationType == "Warehouse" ? dto.ToWarehouseId : null,
                DestinationType = destinationType,
                CustomerId = destinationType == "Customer" ? dto.CustomerId : null,
                CustomerName = destinationType == "Customer" ? customerName : null,
                Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes,
                Status = "جارى التعميد",

                RequesterName = string.IsNullOrWhiteSpace(dto.RequesterName) ? null : dto.RequesterName,
                DepartmentCategoryId = dto.DepartmentCategoryId,

                StoreKeeperSignature = storeKeeperBytes,
                StoreKeeperSignatureMimeType = storeKeeperMime,

                RequesterSignature = requesterBytes,
                RequesterSignatureMimeType = requesterMime,

                Lines = new List<MaterialIssueLine>()
            };

            int lineNo = 1;
            foreach (var l in dto.Lines)
            {
                var lineResult = await BuildMaterialIssueLineAsync(l, dto.FromWarehouseId, lineNo++);
                if (lineResult.Error != null) return BadRequest(lineResult.Error);
                mi.Lines.Add(lineResult.Line!);
            }

            _db.MaterialIssues.Add(mi);
            await _db.SaveChangesAsync();

            return Ok(MapToResponseDto(mi));
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] MaterialIssueUpdateDto dto)
        {
            if (dto == null) return BadRequest("Invalid payload");

            var mi = await _db.MaterialIssues
                .Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (mi == null) return NotFound("Material Issue not found");

            if (mi.Status == "تم التعميد" || mi.Status == "مرفوض")
                return BadRequest("This request is locked and cannot be edited.");

            var destinationType = NormalizeDestinationType(dto.DestinationType ?? mi.DestinationType);

            if (destinationType == "Warehouse")
            {
                if (!dto.ToWarehouseId.HasValue || dto.ToWarehouseId.Value <= 0)
                    return BadRequest("toWarehouseId is required");

                if (mi.FromWarehouseId == dto.ToWarehouseId.Value)
                    return BadRequest("fromWarehouseId and toWarehouseId cannot be the same");

                mi.ToWarehouseId = dto.ToWarehouseId;
                mi.CustomerId = null;
                mi.CustomerName = null;
            }
            else if (destinationType == "Customer")
            {
                if (!dto.CustomerId.HasValue || dto.CustomerId.Value <= 0)
                    return BadRequest("customerId is required");

                mi.ToWarehouseId = null;
                mi.CustomerId = dto.CustomerId;
                mi.CustomerName = await _db.Customers
                    .AsNoTracking()
                    .Where(c => c.Id == dto.CustomerId.Value)
                    .Select(c => c.Name)
                    .FirstOrDefaultAsync() ?? dto.CustomerName;
            }
            else
            {
                return BadRequest("destinationType must be Warehouse or Customer");
            }

            mi.DestinationType = destinationType;
            mi.OperatingOrderNumber = dto.OperatingOrderNumber;
            mi.DepartmentCategoryId = dto.DepartmentCategoryId;
            mi.RequesterName = string.IsNullOrWhiteSpace(dto.RequesterName) ? null : dto.RequesterName.Trim();
            mi.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

            if (dto.ClearRequesterSignature == true)
            {
                mi.RequesterSignature = null;
                mi.RequesterSignatureMimeType = null;
            }
            else if (!string.IsNullOrWhiteSpace(dto.RequesterSignatureBase64))
            {
                if (!TryParseDataUrl(dto.RequesterSignatureBase64!, out var bytes, out var mime))
                    return BadRequest("Invalid requesterSignatureBase64");
                mi.RequesterSignature = bytes;
                mi.RequesterSignatureMimeType = mime;
            }

            if (dto.ClearStoreKeeperSignature == true)
            {
                mi.StoreKeeperSignature = null;
                mi.StoreKeeperSignatureMimeType = null;
            }
            else if (!string.IsNullOrWhiteSpace(dto.StoreKeeperSignatureBase64))
            {
                if (!TryParseDataUrl(dto.StoreKeeperSignatureBase64!, out var bytes, out var mime))
                    return BadRequest("Invalid storeKeeperSignatureBase64");
                mi.StoreKeeperSignature = bytes;
                mi.StoreKeeperSignatureMimeType = mime;
            }

            if (dto.Lines == null || dto.Lines.Count == 0)
                return BadRequest("At least one line is required");

            mi.Lines.Clear();

            int lineNo = 1;
            foreach (var l in dto.Lines)
            {
                var lineResult = await BuildMaterialIssueLineAsync(l, mi.FromWarehouseId, lineNo++);
                if (lineResult.Error != null) return BadRequest(lineResult.Error);
                mi.Lines.Add(lineResult.Line!);
            }

            await _db.SaveChangesAsync();
            return Ok(MapToResponseDto(mi));
        }

        [HttpPut("{id:int}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] MaterialIssueStatusDto dto)
        {
            if (dto == null) return BadRequest("Invalid payload");
            if (string.IsNullOrWhiteSpace(dto.Status)) return BadRequest("status is required");

            var mi = await _db.MaterialIssues.FirstOrDefaultAsync(x => x.Id == id);
            if (mi == null) return NotFound("Material Issue not found");

            if (mi.Status == "تم التعميد" || mi.Status == "مرفوض")
                return BadRequest("This request is locked and cannot change status.");

            var s = dto.Status.Trim();

            if (s != "جارى التعميد" && s != "تم التعميد" && s != "مرفوض")
                return BadRequest("Invalid status value");

            mi.Status = s;
            await _db.SaveChangesAsync();

            return Ok(new { status = mi.Status });
        }

        [HttpPut("{id:int}/decision")]
        public async Task<IActionResult> Decision(int id, [FromBody] MaterialIssueDecisionDto dto)
        {
            if (dto == null) return BadRequest("Invalid payload");
            if (string.IsNullOrWhiteSpace(dto.Decision)) return BadRequest("decision is required");

            var mi = await _db.MaterialIssues.FirstOrDefaultAsync(x => x.Id == id);
            if (mi == null) return NotFound("Material Issue not found");

            if (mi.Status == "تم التعميد" || mi.Status == "مرفوض")
                return BadRequest("This request is locked and cannot change decision.");

            var decision = dto.Decision.Trim().ToLowerInvariant();

            if (decision == "accept")
                mi.Status = "تم التعميد";
            else if (decision == "reject")
                mi.Status = "مرفوض";
            else
                return BadRequest("decision must be 'accept' or 'reject'");

            await _db.SaveChangesAsync();
            return Ok(new { status = mi.Status });
        }

        public class MaterialIssueUpdateDto
        {
            public int? OperatingOrderNumber { get; set; }
            public int? ToWarehouseId { get; set; }
            public string? DestinationType { get; set; } = "Warehouse";
            public int? CustomerId { get; set; }
            public string? CustomerName { get; set; }
            public int? DepartmentCategoryId { get; set; }

            public string? RequesterName { get; set; }
            public string? Notes { get; set; }

            public string? RequesterSignatureBase64 { get; set; }
            public bool? ClearRequesterSignature { get; set; }

            public string? StoreKeeperSignatureBase64 { get; set; }
            public bool? ClearStoreKeeperSignature { get; set; }

            public List<MaterialIssueLineCreateDto> Lines { get; set; } = new();
        }

        public class MaterialIssueStatusDto
        {
            public string? Status { get; set; }
        }

        public class MaterialIssueDecisionDto
        {
            public string? Decision { get; set; }
        }

        private async Task<(MaterialIssueLine? Line, string? Error)> BuildMaterialIssueLineAsync(
            MaterialIssueLineCreateDto l,
            int fromWarehouseId,
            int lineNo)
        {
            if (l == null) return (null, "Invalid line");
            if (l.RequestedQty <= 0) return (null, "requestedQty must be positive");

            var itemType = NormalizeItemType(l.ItemType, l.FinalProductId.HasValue && l.FinalProductId.Value > 0);

            if (itemType == "FinalProduct")
            {
                if (!l.FinalProductId.HasValue || l.FinalProductId.Value <= 0)
                    return (null, "finalProductId is required");

                var finalProduct = await _db.FinalProducts
                    .AsNoTracking()
                    .Include(p => p.Components)
                    .Include(p => p.IndirectCosts)
                    .FirstOrDefaultAsync(p => p.Id == l.FinalProductId.Value);

                if (finalProduct == null)
                    return (null, $"FinalProduct {l.FinalProductId.Value} not found");

                var available = await _db.WarehouseStocks
                    .AsNoTracking()
                    .Where(x =>
                        x.WarehouseId == fromWarehouseId &&
                        x.FinalProductId == l.FinalProductId.Value)
                    .SumAsync(x => (decimal?)x.Quantity) ?? 0m;

                if (available < l.RequestedQty)
                    return (null, $"Insufficient stock for {finalProduct.Name}. Available={available}, Requested={l.RequestedQty}");

                var lots = await _db.StockInVoucherItems
                    .AsNoTracking()
                    .Include(x => x.StockInVoucher)
                    .Where(x =>
                        x.WarehouseId == fromWarehouseId &&
                        x.FinalProductId == l.FinalProductId.Value &&
                        x.RemainingQuantity > 0)
                    .OrderBy(x => x.StockInVoucher!.TransferDate)
                    .ThenBy(x => x.Id)
                    .Select(x => new StockLot { Qty = x.RemainingQuantity, Price = x.Price })
                    .ToListAsync();

                decimal unitPrice;
                decimal totalCost;
                if (lots.Sum(x => x.Qty) >= l.RequestedQty)
                {
                    (unitPrice, totalCost) = ComputeFifoCost(lots, l.RequestedQty);
                }
                else
                {
                    unitPrice = CalculateFinalProductUnitCost(finalProduct);
                    totalCost = Math.Round(unitPrice * l.RequestedQty, 2);
                }

                return (new MaterialIssueLine
                {
                    LineNo = lineNo,
                    ItemType = "FinalProduct",
                    ProductId = null,
                    FinalProductId = l.FinalProductId,
                    ProductCode = finalProduct.Code ?? "",
                    ProductName = finalProduct.Name ?? "",
                    Unit = finalProduct.Unit ?? "",
                    ColorCode = "",
                    RequestedQty = l.RequestedQty,
                    AvailableQtyAtTime = available,
                    UnitPrice = unitPrice,
                    TotalCost = totalCost,
                    Notes = l.Notes
                }, null);
            }

            if (!l.ProductId.HasValue || l.ProductId.Value <= 0)
                return (null, "productId is required");

            var product = await _db.Products
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == l.ProductId.Value);

            if (product == null)
                return (null, $"Product {l.ProductId.Value} not found");

            var productAvailable = await _db.WarehouseStocks
                .AsNoTracking()
                .Where(x =>
                    x.WarehouseId == fromWarehouseId &&
                    x.ProductId == l.ProductId.Value)
                .SumAsync(x => (decimal?)x.Quantity) ?? 0m;

            if (productAvailable < l.RequestedQty)
                return (null, $"Insufficient stock for {product.Name}. Available={productAvailable}, Requested={l.RequestedQty}");

            var productLots = await _db.StockInVoucherItems
                .AsNoTracking()
                .Include(x => x.StockInVoucher)
                .Where(x =>
                    x.WarehouseId == fromWarehouseId &&
                    x.ProductId == l.ProductId.Value &&
                    x.RemainingQuantity > 0)
                .OrderBy(x => x.StockInVoucher!.TransferDate)
                .ThenBy(x => x.Id)
                .Select(x => new StockLot { Qty = x.RemainingQuantity, Price = x.Price })
                .ToListAsync();

            decimal productUnitPrice;
            decimal productTotalCost;
            if (productLots.Sum(x => x.Qty) >= l.RequestedQty)
            {
                (productUnitPrice, productTotalCost) = ComputeFifoCost(productLots, l.RequestedQty);
            }
            else
            {
                productUnitPrice = product.Price;
                productTotalCost = Math.Round(productUnitPrice * l.RequestedQty, 2);
            }

            return (new MaterialIssueLine
            {
                LineNo = lineNo,
                ItemType = "Product",
                ProductId = l.ProductId,
                FinalProductId = null,
                ProductCode = product.Code ?? "",
                ProductName = product.Name ?? "",
                Unit = product.Unit ?? "",
                ColorCode = product.ColorCode ?? "",
                RequestedQty = l.RequestedQty,
                AvailableQtyAtTime = productAvailable,
                UnitPrice = productUnitPrice,
                TotalCost = productTotalCost,
                Notes = l.Notes
            }, null);
        }

        private static string NormalizeDestinationType(string? value)
        {
            var v = (value ?? "Warehouse").Trim();
            if (v.Equals("Customer", StringComparison.OrdinalIgnoreCase) || v == "مشتري")
                return "Customer";
            return "Warehouse";
        }

        private static string NormalizeItemType(string? value, bool hasFinalProductId)
        {
            var v = (value ?? "").Trim();
            if (hasFinalProductId || v.Equals("FinalProduct", StringComparison.OrdinalIgnoreCase) || v == "منتج تام")
                return "FinalProduct";
            return "Product";
        }

        private static bool TryParseDataUrl(string input, out byte[] bytes, out string? mime)
        {
            bytes = Array.Empty<byte>();
            mime = null;

            var s = input.Trim();

            if (s.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                var commaIndex = s.IndexOf(',');
                if (commaIndex < 0) return false;

                var meta = s.Substring(5, commaIndex - 5);
                var base64 = s.Substring(commaIndex + 1);

                var semi = meta.IndexOf(';');
                mime = semi >= 0 ? meta.Substring(0, semi) : meta;

                try
                {
                    bytes = Convert.FromBase64String(base64);
                    if (bytes.Length == 0) return false;
                    if (string.IsNullOrWhiteSpace(mime)) mime = MediaTypeNames.Image.Png;
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            try
            {
                bytes = Convert.FromBase64String(s);
                if (bytes.Length == 0) return false;
                mime = MediaTypeNames.Image.Png;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static decimal CalculateFinalProductUnitCost(FinalProduct finalProduct)
        {
            if (finalProduct == null) return 0m;

            var directMaterialsCost = finalProduct.Components == null
                ? 0m
                : finalProduct.Components.Sum(c => (decimal)c.Quantity * (decimal)c.Price);

            var industrialIndirectCost = finalProduct.IndirectCosts == null
                ? 0m
                : finalProduct.IndirectCosts
                    .Where(c => IsIndustrialCostClassification(c.MainClassification))
                    .Sum(c => (decimal)c.UnitCost);

            return Math.Round(directMaterialsCost + industrialIndirectCost, 2);
        }

        private static bool IsIndustrialCostClassification(string? mainClassification)
        {
            var value = NormalizeArabicText(mainClassification);

            return value == NormalizeArabicText("تكلفة الرواتب والأجور الأنتاجية")
                || value == NormalizeArabicText("تكلفة الرواتب والأجور الإنتاجية")
                || value == NormalizeArabicText("تكلفة الرواتب والاجور الأنتاجية")
                || value == NormalizeArabicText("تكلفة الرواتب والاجور الإنتاجية")
                || value == NormalizeArabicText("المصاريف التشغيلية الإضافية")
                || value == NormalizeArabicText("المصاريف التشغيليه الإضافية")
                || value == NormalizeArabicText("المصاريف التشغيلية الاضافية")
                || value == NormalizeArabicText("المصاريف التشغيليه الاضافيه");
        }

        private static string NormalizeArabicText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            return value
                .Trim()
                .Replace("إ", "ا")
                .Replace("أ", "ا")
                .Replace("آ", "ا")
                .Replace("ى", "ي")
                .Replace("ة", "ه")
                .Replace("ؤ", "و")
                .Replace("ئ", "ي")
                .Replace("ـ", "")
                .Replace("  ", " ");
        }

        private sealed class StockLot
        {
            public decimal Qty { get; set; }
            public decimal Price { get; set; }
        }

        private static (decimal unitPrice, decimal totalCost) ComputeFifoCost(List<StockLot> lots, decimal qtyNeeded)
        {
            if (lots == null || lots.Count == 0 || qtyNeeded <= 0)
                return (0m, 0m);

            var remaining = qtyNeeded;
            decimal totalCost = 0m;
            decimal totalTake = 0m;

            foreach (var lot in lots)
            {
                if (remaining <= 0) break;
                var take = Math.Min(remaining, lot.Qty);
                totalCost += take * lot.Price;
                totalTake += take;
                remaining -= take;
            }

            if (totalTake <= 0) return (0m, 0m);

            var unitPrice = Math.Round(totalCost / totalTake, 2);
            return (unitPrice, Math.Round(totalCost, 2));
        }

        private MaterialIssueResponseDto MapToResponseDto(MaterialIssue mi)
        {
            string Abs(string relative)
                => $"{Request.Scheme}://{Request.Host}{relative}";

            var hasStore = mi.StoreKeeperSignature != null && mi.StoreKeeperSignature.Length > 0;
            var hasReq = mi.RequesterSignature != null && mi.RequesterSignature.Length > 0;

            return new MaterialIssueResponseDto
            {
                Id = mi.Id,
                CreatedAt = mi.CreatedAt,
                OperatingOrderNumber = mi.OperatingOrderNumber,
                FromWarehouseId = mi.FromWarehouseId,
                ToWarehouseId = mi.ToWarehouseId,
                DestinationType = string.IsNullOrWhiteSpace(mi.DestinationType) ? "Warehouse" : mi.DestinationType,
                CustomerId = mi.CustomerId,
                CustomerName = mi.CustomerName,
                Notes = mi.Notes,
                Status = mi.Status,

                RequesterName = mi.RequesterName,
                DepartmentCategoryId = mi.DepartmentCategoryId,

                HasStoreKeeperSignature = hasStore,
                StoreKeeperSignatureUrl = hasStore ? Abs($"/api/MaterialIssues/{mi.Id}/storekeeper-signature") : null,

                HasRequesterSignature = hasReq,
                RequesterSignatureUrl = hasReq ? Abs($"/api/MaterialIssues/{mi.Id}/requester-signature") : null,

                Lines = mi.Lines?.OrderBy(x => x.LineNo).Select(l => new MaterialIssueLineResponseDto
                {
                    LineNo = l.LineNo,
                    ItemType = string.IsNullOrWhiteSpace(l.ItemType) ? "Product" : l.ItemType,
                    ProductId = l.ProductId,
                    FinalProductId = l.FinalProductId,
                    ProductCode = l.ProductCode,
                    ProductName = l.ProductName,
                    Unit = l.Unit,
                    ColorCode = l.ColorCode,
                    RequestedQty = l.RequestedQty,
                    AvailableQtyAtTime = l.AvailableQtyAtTime,
                    UnitPrice = l.UnitPrice,
                    TotalCost = l.TotalCost,
                    Notes = l.Notes
                }).ToList() ?? new List<MaterialIssueLineResponseDto>()
            };
        }
    }
}