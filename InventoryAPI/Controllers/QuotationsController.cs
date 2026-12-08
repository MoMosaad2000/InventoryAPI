using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Services.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Globalization;
using System.Security.Claims;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class QuotationsController : ControllerBase
    {
        private readonly InventoryDbContext _db;
        private readonly ISecureFileStorageService _fileStorage;

        public QuotationsController(
            InventoryDbContext db,
            ISecureFileStorageService fileStorage)
        {
            _db = db;
            _fileStorage = fileStorage;
        }

        private int CurrentUserId =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
                ? id
                : 0;

        private bool IsQuotationOwner(Quotation quotation) =>
            CurrentUserId > 0 &&
            quotation.CreatedByUserId.HasValue &&
            quotation.CreatedByUserId.Value == CurrentUserId;

        private IActionResult QuotationOwnerForbidden()
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                success = false,
                message = "غير مسموح لك بتعديل عرض سعر أنشأه مستخدم آخر."
            });
        }

        private async Task<string?> ResolveSalesmanAsync(Quotation quotation)
        {
            if (!quotation.SalesmanId.HasValue || quotation.SalesmanId.Value <= 0)
                return "يرجى اختيار المندوب من القائمة.";

            var salesman = await _db.Salesmen
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == quotation.SalesmanId.Value);

            if (salesman == null)
                return "المندوب المحدد غير موجود.";

            quotation.RepresentativeName = (salesman.Name ?? string.Empty).Trim();
            return null;
        }

        private string? NormalizeFinalProductImageUrl(string? imagePath)
        {
            if (string.IsNullOrWhiteSpace(imagePath))
                return null;

            var value = imagePath.Trim().Replace("\\", "/");
            var fileName = Path.GetFileName(
                Uri.TryCreate(value, UriKind.Absolute, out var absoluteUri)
                    ? absoluteUri.LocalPath
                    : value);

            if (string.IsNullOrWhiteSpace(fileName))
                return null;

            return $"{Request.Scheme}://{Request.Host}/api/FinalProduct/image/{Uri.EscapeDataString(fileName)}";
        }

        // ✅ Create/ensure local customer record (NOT Basma) for manual entry names.
        // This lets the new customer appear in other pages that read from /api/Customers.
        public class EnsureCustomerDto
        {
            public string? Name { get; set; }
        }

        [HttpPost("ensure-customer")]
        public async Task<IActionResult> EnsureCustomer([FromBody] EnsureCustomerDto dto)
        {
            var name = (dto?.Name ?? "").Trim();
            if (string.IsNullOrWhiteSpace(name))
                return BadRequest(new { message = "Customer name is required" });

            // Try find existing by name
            var existing = await _db.Customers.FirstOrDefaultAsync(x => x.Name == name);
            if (existing != null)
                return Ok(new { id = existing.Id, name = existing.Name });

            var customer = new Customer
            {
                Name = name,
                ContactInfo = "",
                TaxNumber = "",
                Address = "",
                DeliveryLocation = "",
                Email = ""
            };

            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();

            return Ok(new { id = customer.Id, name = customer.Name });
        }



        public sealed class QuotationImageUploadDto
        {
            public IFormFile? File { get; set; }
        }

        [HttpPost("upload-image")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(15 * 1024 * 1024)]
        public async Task<IActionResult> UploadQuotationImage(
            [FromForm] QuotationImageUploadDto dto)
        {
            if (dto?.File == null || dto.File.Length == 0)
                return BadRequest(new { message = "لم يتم اختيار ملف." });

            try
            {
                var saved = await _fileStorage.SaveAsync(
                    StorageAreas.Quotations,
                    dto.File,
                    HttpContext.RequestAborted);

                var imageUrl = Url.Action(
                    nameof(GetQuotationImage),
                    "Quotations",
                    new { fileName = saved.FileName },
                    Request.Scheme);

                return Ok(new
                {
                    imageUrl,
                    fileName = saved.FileName,
                    storageKey = saved.StorageKey
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [AllowAnonymous]
        [HttpGet("image/{fileName}")]
        [ResponseCache(Duration = 3600, Location = ResponseCacheLocation.Any)]
        public IActionResult GetQuotationImage(string fileName)
        {
            var safeFileName = _fileStorage.ExtractFileName(fileName);
            if (string.IsNullOrWhiteSpace(safeFileName))
                return BadRequest();

            var fullPath = _fileStorage.ResolvePhysicalPath(
                StorageAreas.Quotations,
                safeFileName,
                "uploads/quotations",
                "Uploads/quotations",
                "wwwroot/uploads/quotations");

            if (string.IsNullOrWhiteSpace(fullPath))
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            var stream = new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            return File(
                stream,
                _fileStorage.GetContentType(safeFileName),
                enableRangeProcessing: true);
        }


        private static string NormalizeSaudiMobile(string? value)
        {
            return new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        }

        private static bool IsValidSaudiMobile(string? value)
        {
            var mobile = NormalizeSaudiMobile(value);
            return mobile.Length == 10 && mobile.StartsWith("05", StringComparison.Ordinal);
        }

        private static string NormalizeCustomerType(string? value)
        {
            return string.Equals(value?.Trim(), "Business", StringComparison.OrdinalIgnoreCase)
                ? "Business"
                : "Individual";
        }

        private static string NormalizeText(string? value) => (value ?? string.Empty).Trim();
        private static string NormalizeDigits(string? value) =>
            new string((value ?? string.Empty).Where(char.IsDigit).ToArray());

        private static bool ContainsLetter(string value) => value.Any(char.IsLetter);

        private static string? ValidateAndNormalizeCustomerData(Quotation quotation)
        {
            quotation.CustomerType = NormalizeCustomerType(quotation.CustomerType);
            quotation.Street = NormalizeText(quotation.Street);
            quotation.District = NormalizeText(quotation.District);
            quotation.City = NormalizeText(quotation.City);
            quotation.Country = NormalizeText(quotation.Country);
            quotation.BuildingNumber = NormalizeDigits(quotation.BuildingNumber);
            quotation.PostalCode = NormalizeDigits(quotation.PostalCode);
            quotation.AdditionalNumber = NormalizeDigits(quotation.AdditionalNumber);

            if (quotation.CustomerType == "Individual")
            {
                quotation.Street = string.Empty;
                quotation.District = string.Empty;
                quotation.City = string.Empty;
                quotation.Country = string.Empty;
                quotation.BuildingNumber = string.Empty;
                quotation.PostalCode = string.Empty;
                quotation.AdditionalNumber = string.Empty;
                return null;
            }

            if (quotation.Street.Length <= 5 || !ContainsLetter(quotation.Street))
                return "الشارع مطلوب ويجب أن يحتوي على حروف ويكون أكثر من 5 أحرف.";
            if (quotation.District.Length <= 3 || !ContainsLetter(quotation.District))
                return "الحي مطلوب ويجب أن يحتوي على حروف ويكون أكثر من 3 أحرف.";
            if (quotation.City.Length <= 2 || !ContainsLetter(quotation.City))
                return "المدينة مطلوبة ويجب أن تحتوي على حروف وتكون أكثر من حرفين.";
            if (quotation.Country.Length <= 5 || !ContainsLetter(quotation.Country))
                return "البلد مطلوبة ويجب أن تحتوي على حروف وتكون أكثر من 5 أحرف.";
            if (quotation.BuildingNumber.Length != 4)
                return "رقم المبنى مطلوب ويجب أن يتكون من 4 أرقام بالضبط.";
            if (quotation.PostalCode.Length != 5)
                return "الرمز البريدي مطلوب ويجب أن يتكون من 5 أرقام بالضبط.";
            if (quotation.AdditionalNumber.Length != 4)
                return "الرقم الإضافي مطلوب ويجب أن يتكون من 4 أرقام بالضبط.";

            return null;
        }

        private async Task<string?> NormalizeQuotationLinesAsync(Quotation quotation)
        {
            quotation.Lines ??= new List<QuotationLine>();
            if (quotation.Lines.Count == 0)
                return "يجب إضافة منتج واحد على الأقل إلى عرض السعر.";

            var codes = quotation.Lines
                .Select(x => (x.ProductCode ?? string.Empty).Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var products = await _db.FinalProducts
                .Where(x => codes.Contains(x.Code))
                .ToListAsync();

            foreach (var line in quotation.Lines)
            {
                var code = (line.ProductCode ?? string.Empty).Trim();
                var product = products.FirstOrDefault(x =>
                    string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));

                if (product == null)
                    return $"كود المنتج '{code}' غير موجود ضمن المنتجات التامة.";

                if (line.Quantity <= 0)
                    return $"كمية المنتج '{product.Name}' يجب أن تكون أكبر من صفر.";

                if (line.UnitPrice <= 0)
                    return $"سعر الوحدة للمنتج '{product.Name}' يجب أن يكون أكبر من صفر.";

                line.ProductCode = product.Code;
                line.ProductName = product.Name;
                line.Unit = product.Unit;
                line.UnitPrice = Math.Round(line.UnitPrice, 2);

                // Discount is stored as a percentage (0..100), not as a fixed amount.
                if (line.Discount < 0 || line.Discount > 100)
                    return $"نسبة الخصم للمنتج '{product.Name}' يجب أن تكون من 0% إلى 100%.";

                line.Discount = Math.Round(line.Discount, 2);
                line.ImageUrl = NormalizeFinalProductImageUrl(product.ImagePath);
            }

            return null;
        }


        private async Task ApplyLiveProductNamesAsync(Quotation quotation)
        {
            quotation.Lines ??= new List<QuotationLine>();

            var codes = quotation.Lines
                .Select(x => (x.ProductCode ?? string.Empty).Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (codes.Count == 0)
                return;

            var finalProducts = await _db.FinalProducts
                .AsNoTracking()
                .Where(x => codes.Contains(x.Code))
                .Select(x => new FinalProduct
                {
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync();

            var nameMap = ProductNameResolver.BuildNameMap(finalProducts);

            foreach (var line in quotation.Lines)
            {
                line.ProductName = ProductNameResolver.Resolve(
                    nameMap,
                    line.ProductCode ?? string.Empty,
                    line.ProductName ?? string.Empty);
            }
        }

        private void ComputeTotals(Quotation q)
        {
            q.TaxRate = 0.15m;

            decimal subtotalBeforeDiscount = 0m;
            decimal totalDiscount = 0m;
            decimal totalAfterDiscount = 0m;
            decimal totalTax = 0m;

            foreach (var l in q.Lines)
            {
                var raw = l.UnitPrice * l.Quantity;
                if (raw < 0) raw = 0;

                // Discount is a percentage. Example: 1000 with 10% => 900 before tax.
                var discountPercent = Math.Clamp(l.Discount, 0m, 100m);
                var discountAmount = raw * (discountPercent / 100m);
                var afterDiscount = raw - discountAmount;

                // LineSubtotal = الإجمالي قبل الخصم وبدون الضريبة
                l.LineSubtotal = Math.Round(raw, 2);
                l.Discount = Math.Round(discountPercent, 2);
                l.LineTax = Math.Round(afterDiscount * q.TaxRate, 2);
                l.LineTotalWithTax = Math.Round(afterDiscount + l.LineTax, 2);

                subtotalBeforeDiscount += l.LineSubtotal;
                totalDiscount += Math.Round(discountAmount, 2);
                totalAfterDiscount += Math.Round(afterDiscount, 2);
                totalTax += l.LineTax;
            }

            // Subtotal = الإجمالي قبل الخصم وبدون الضريبة
            q.Subtotal = Math.Round(subtotalBeforeDiscount, 2);
            q.TotalDiscount = Math.Round(totalDiscount, 2);
            q.TotalAfterDiscount = Math.Round(totalAfterDiscount, 2);
            q.TaxTotal = Math.Round(totalTax, 2);
            q.TotalWithTax = Math.Round(q.TotalAfterDiscount + q.TaxTotal, 2);

            if (q.DownPayment < 0) q.DownPayment = 0;
            q.RemainingAmount = Math.Round(q.TotalWithTax - q.DownPayment, 2);
            if (q.RemainingAmount < 0) q.RemainingAmount = 0;
        }

        private async Task<string> GenerateNextQuotationNumberAsync()
        {
            var existNum = await _db.Quotations
                .AsNoTracking()
                .Select(q => q.QuotationNumber)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var numStr in existNum)
            {
                if (int.TryParse(numStr, out int parseNum))
                {
                    if (parseNum > maxNumber)
                        maxNumber = parseNum;
                }
            }

            return (maxNumber + 1).ToString(CultureInfo.InvariantCulture);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? search,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            page = Math.Max(page, 1);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = _db.Quotations
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x =>
                    x.QuotationNumber.Contains(term) ||
                    x.CustomerName.Contains(term));
            }

            var list = await query
                .OrderByDescending(x => x.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    x.Id,
                    x.QuotationNumber,
                    x.CustomerName,
                    x.CustomerType,
                    x.RepresentativeName,
                    x.SalesmanId,
                    x.InstallationDate,
                    x.TotalWithTax,
                    x.IsConvertedToSalesOrder,
                    x.CreatedAt,
                    x.UpdatedAt,
                    x.CreatedByUserId,
                    CreatedByUsername = x.CreatedByUser != null ? x.CreatedByUser.Username : null,
                    CanEdit = x.CreatedByUserId.HasValue
                        && x.CreatedByUserId.Value == CurrentUserId
                        && !x.IsConvertedToSalesOrder
                })
                .ToListAsync();

            return Ok(list);
        }

        [HttpGet("by-number/{quotationNumber}")]
        public async Task<IActionResult> GetByNumber(string quotationNumber)
        {
            var number = (quotationNumber ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(number))
                return BadRequest(new { message = "رقم عرض السعر مطلوب." });

            var numericId = int.TryParse(number, out var parsedId) ? parsedId : (int?)null;
            var quotation = await _db.Quotations
                .AsNoTracking()
                .Include(x => x.Lines)
                .Include(x => x.CreatedByUser)
                .FirstOrDefaultAsync(x => x.QuotationNumber == number || (numericId.HasValue && x.Id == numericId.Value));

            if (quotation == null)
                return NotFound(new { message = "عرض السعر غير موجود." });

            await ApplyLiveProductNamesAsync(quotation);
            // Important: detail reads must use the same percentage-discount calculation as create/update.
            // AsNoTracking keeps this response-only and does not overwrite the database.
            ComputeTotals(quotation);
            quotation.CreatedByUsername = quotation.CreatedByUser?.Username;
            quotation.CanEdit = IsQuotationOwner(quotation) && !quotation.IsConvertedToSalesOrder;
            return Ok(quotation);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var q = await _db.Quotations
                .AsNoTracking()
                .Include(x => x.Lines)
                .Include(x => x.CreatedByUser)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (q == null)
                return NotFound();

            await ApplyLiveProductNamesAsync(q);
            // Rebuild financial fields from Quantity + UnitPrice + Discount% for old and new quotations.
            ComputeTotals(q);
            q.CreatedByUsername = q.CreatedByUser?.Username;
            q.CanEdit = IsQuotationOwner(q) && !q.IsConvertedToSalesOrder;
            return Ok(q);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] Quotation q)
        {
            if (q == null)
                return BadRequest(new { message = "بيانات عرض السعر غير صحيحة." });

            q.CustomerName = (q.CustomerName ?? string.Empty).Trim();
            q.CustomerAddress = (q.CustomerAddress ?? string.Empty).Trim();
            q.CustomerMobile = NormalizeSaudiMobile(q.CustomerMobile);

            if (string.IsNullOrWhiteSpace(q.CustomerName))
                return BadRequest(new { message = "اسم العميل مطلوب." });

            if (!IsValidSaudiMobile(q.CustomerMobile))
                return BadRequest(new { message = "رقم جوال العميل مطلوب ويجب أن يبدأ بـ 05 ويتكون من 10 أرقام بالضبط." });

            var customerDataError = ValidateAndNormalizeCustomerData(q);
            if (customerDataError != null)
                return BadRequest(new { message = customerDataError });

            var salesmanError = await ResolveSalesmanAsync(q);
            if (salesmanError != null)
                return BadRequest(new { message = salesmanError });

            var linesError = await NormalizeQuotationLinesAsync(q);
            if (linesError != null)
                return BadRequest(new { message = linesError });

            if (CurrentUserId <= 0)
                return Unauthorized(new { message = "تعذر تحديد المستخدم الحالي." });

            q.Id = 0;
            q.CreatedByUserId = CurrentUserId;
            q.CreatedByUser = null;
            q.CreatedByUsername = null;
            q.CanEdit = false;
            q.IsConvertedToSalesOrder = false;
            q.SalesOrderId = null;
            q.ConvertedAt = null;
            q.CreatedAt = DateTime.UtcNow;
            q.UpdatedAt = null;
            foreach (var line in q.Lines)
            {
                line.Id = 0;
                line.QuotationId = 0;
                line.Quotation = null;
            }
            ComputeTotals(q);

            // توليد رقم العرض تلقائياً قبل الحفظ بناءً على أكبر رقم أخير موجود
            if (string.IsNullOrWhiteSpace(q.QuotationNumber))
            {
                q.QuotationNumber = await GenerateNextQuotationNumberAsync();
            }

            _db.Quotations.Add(q);
            await _db.SaveChangesAsync();

            q.CreatedByUsername = User.FindFirst(ClaimTypes.Name)?.Value;
            q.CanEdit = true;
            return Ok(q);
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] Quotation dto)
        {
            var quotation = await _db.Quotations
                .Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (quotation == null)
                return NotFound(new { message = "عرض السعر غير موجود." });

            if (!IsQuotationOwner(quotation))
                return QuotationOwnerForbidden();

            if (quotation.IsConvertedToSalesOrder)
                return Conflict(new { message = "تم تحويل عرض السعر إلى أمر بيع، ولذلك لا يمكن تعديله." });

            // Business rule: the assigned salesman is immutable after creation.
            // Ownership of the quotation must never be passed to another salesman during edit.
            if (quotation.SalesmanId.HasValue && quotation.SalesmanId.Value > 0)
            {
                if (!dto.SalesmanId.HasValue || dto.SalesmanId.Value != quotation.SalesmanId.Value)
                    return Conflict(new { message = "لا يمكن تغيير المندوب بعد إنشاء عرض السعر. يمكنك تعديل باقي بيانات العرض فقط." });
            }
            else if (!string.Equals(
                (quotation.RepresentativeName ?? string.Empty).Trim(),
                (dto.RepresentativeName ?? string.Empty).Trim(),
                StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(new { message = "لا يمكن تغيير المندوب بعد إنشاء عرض السعر." });
            }

            dto.CustomerName = (dto.CustomerName ?? string.Empty).Trim();
            dto.CustomerAddress = (dto.CustomerAddress ?? string.Empty).Trim();
            dto.CustomerMobile = NormalizeSaudiMobile(dto.CustomerMobile);

            if (string.IsNullOrWhiteSpace(dto.CustomerName))
                return BadRequest(new { message = "اسم العميل مطلوب." });

            if (!IsValidSaudiMobile(dto.CustomerMobile))
                return BadRequest(new { message = "رقم جوال العميل مطلوب ويجب أن يبدأ بـ 05 ويتكون من 10 أرقام بالضبط." });

            var customerDataError = ValidateAndNormalizeCustomerData(dto);
            if (customerDataError != null)
                return BadRequest(new { message = customerDataError });

            var salesmanError = await ResolveSalesmanAsync(dto);
            if (salesmanError != null)
                return BadRequest(new { message = salesmanError });

            var linesError = await NormalizeQuotationLinesAsync(dto);
            if (linesError != null)
                return BadRequest(new { message = linesError });

            quotation.CustomerName = dto.CustomerName;
            quotation.CustomerAddress = dto.CustomerAddress;
            quotation.CustomerMobile = dto.CustomerMobile;
            quotation.CustomerType = dto.CustomerType;
            quotation.Street = dto.Street;
            quotation.District = dto.District;
            quotation.City = dto.City;
            quotation.Country = dto.Country;
            quotation.BuildingNumber = dto.BuildingNumber;
            quotation.PostalCode = dto.PostalCode;
            quotation.AdditionalNumber = dto.AdditionalNumber;
            // SalesmanId / RepresentativeName intentionally remain unchanged during update.
            quotation.InstallationDate = dto.InstallationDate;
            quotation.PaymentTerms = dto.PaymentTerms ?? string.Empty;
            quotation.PaymentMethod = dto.PaymentMethod ?? string.Empty;
            quotation.Notes = dto.Notes;
            quotation.DownPayment = dto.DownPayment;
            quotation.UpdatedAt = DateTime.UtcNow;

            _db.RemoveRange(quotation.Lines);
            quotation.Lines = dto.Lines.Select(line => new QuotationLine
            {
                ProductCode = line.ProductCode,
                ProductName = line.ProductName,
                Unit = line.Unit,
                Quantity = line.Quantity,
                UnitPrice = line.UnitPrice,
                Discount = line.Discount,
                ImageUrl = line.ImageUrl
            }).ToList();

            ComputeTotals(quotation);
            await _db.SaveChangesAsync();
            return Ok(quotation);
        }

        // ✅ GET receipt (Upsert default instead of 404)
        [HttpGet("{id:int}/receipt")]
        public async Task<IActionResult> GetReceipt(int id)
        {
            var exists = await _db.Quotations.AnyAsync(x => x.Id == id);
            if (!exists) return NotFound();

            var r = await _db.PaymentReceipts.FirstOrDefaultAsync(x => x.QuotationId == id);
            if (r == null)
            {
                r = new PaymentReceipt
                {
                    QuotationId = id,
                    ReceiptDate = DateTime.UtcNow.Date,
                    ReceiptNumber = $"RC-{DateTime.UtcNow.Year}-{id.ToString().PadLeft(6, '0')}",
                    UpdatedAt = DateTime.UtcNow
                };

                _db.PaymentReceipts.Add(r);
                await _db.SaveChangesAsync();
            }

            return Ok(r);
        }


        // ✅ PUT signature (Upsert)
        public class SignatureUpsertDto
        {
            public string? SignatureDataUrl { get; set; }
        }

        // Primary route used by frontend
        [HttpPut("{id:int}/signature")]
        public async Task<IActionResult> UpsertSignature(int id, [FromBody] SignatureUpsertDto dto)
        {
            var q = await _db.Quotations.FirstOrDefaultAsync(x => x.Id == id);
            if (q == null) return NotFound();

            q.SignatureDataUrl = dto?.SignatureDataUrl;
            q.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            return Ok(new { id = q.Id, signatureDataUrl = q.SignatureDataUrl });
        }

        // Alias route (some frontends may call this)
        [HttpPut("signature/{id:int}")]
        public Task<IActionResult> UpsertSignatureAlias(int id, [FromBody] SignatureUpsertDto dto)
            => UpsertSignature(id, dto);

        // ✅ PUT receipt (Upsert)
        [HttpPut("{id:int}/receipt")]
        public async Task<IActionResult> UpsertReceipt(int id, [FromBody] PaymentReceiptUpsertDto dto)
        {
            var quotationExists = await _db.Quotations.AnyAsync(x => x.Id == id);
            if (!quotationExists) return NotFound();

            var r = await _db.PaymentReceipts.FirstOrDefaultAsync(x => x.QuotationId == id);
            if (r == null)
            {
                r = new PaymentReceipt { QuotationId = id };
                _db.PaymentReceipts.Add(r);
            }

            // ===== Parse amount safely =====
            decimal amount = 0m;
            if (!string.IsNullOrWhiteSpace(dto.Amount))
            {
                // يقبل 500 أو 500.00 أو 500,00
                var normalized = dto.Amount.Trim().Replace(",", ".");
                decimal.TryParse(normalized, NumberStyles.Any, CultureInfo.InvariantCulture, out amount);
            }

            // ===== Parse date safely =====
            DateTime? receiptDate = null;
            if (!string.IsNullOrWhiteSpace(dto.ReceiptDate))
            {
                // يقبل "YYYY-MM-DD" أو ISO
                if (DateTime.TryParse(dto.ReceiptDate, out var d))
                    receiptDate = d;
            }

            r.FactoryName = dto.FactoryName ?? "";
            r.FactoryAddress = dto.FactoryAddress ?? "";
            r.FactoryPhone = dto.FactoryPhone ?? "";
            r.FactoryCR = dto.FactoryCR ?? "";
            r.FactoryVAT = dto.FactoryVAT ?? "";
            r.ReceiptNumber = dto.ReceiptNumber ?? "";

            r.ReceiptDate = receiptDate;

            r.ReceivedFromName = dto.ReceivedFromName ?? "";
            r.ReceivedFromId = dto.ReceivedFromId ?? "";

            r.Amount = amount;
            r.AmountInWords = dto.AmountInWords ?? "";

            r.PayCash = dto.PayCash;
            r.PayCheck = dto.PayCheck;
            r.PayMada = dto.PayMada;
            r.PayTransfer = dto.PayTransfer;

            r.BankName = dto.BankName ?? "";
            r.CheckNumber = dto.CheckNumber ?? "";

            r.PayForDownPayment = dto.PayForDownPayment;
            r.PayForReady = dto.PayForReady;
            r.PayForStage = dto.PayForStage;
            r.PayForFinal = dto.PayForFinal;
            r.PayForQuotation = dto.PayForQuotation;
            r.PayForSalesOrder = dto.PayForSalesOrder;
            r.PayForOther = dto.PayForOther;

            r.PayForRef = dto.PayForRef ?? "";
            r.ReceiverName = dto.ReceiverName ?? "";
            r.ReceiverJob = dto.ReceiverJob ?? "";

            r.SignatureDataUrl = dto.SignatureDataUrl;
            r.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();
            return Ok(r);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var q = await _db.Quotations.FirstOrDefaultAsync(x => x.Id == id);
            if (q == null)
                return NotFound();

            if (!IsQuotationOwner(q))
                return QuotationOwnerForbidden();

            _db.Quotations.Remove(q);
            await _db.SaveChangesAsync();
            return Ok(new { ok = true });
        }
    }
}