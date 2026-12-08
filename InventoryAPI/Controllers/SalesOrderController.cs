// ✅ Controllers/SalesOrderController.cs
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
    public class SalesOrderController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        // =========================
        // Dynamic sales classification from DB
        // =========================
        private async Task<string?> ResolveSalesClassificationAsync(SalesOrder order)
        {
            if (!order.SalesmanId.HasValue || order.SalesmanId.Value <= 0)
                return "⚠️ يرجى اختيار المندوب من القائمة.";

            var salesman = await _context.Salesmen
                .Include(s => s.Departments)
                    .ThenInclude(d => d.Parent)
                .FirstOrDefaultAsync(s => s.Id == order.SalesmanId.Value);

            if (salesman == null)
                return "⚠️ المندوب المحدد غير موجود.";

            SalesDepartment? selectedDepartment = null;

            if (order.SalesDepartmentId.HasValue && order.SalesDepartmentId.Value > 0)
            {
                selectedDepartment = salesman.Departments
                    .FirstOrDefault(d => d.Id == order.SalesDepartmentId.Value);

                if (selectedDepartment == null)
                    return "⚠️ المندوب المحدد غير مرتبط بالقسم المختار.";
            }
            else if (salesman.Departments.Count == 1)
            {
                selectedDepartment = salesman.Departments[0];
                order.SalesDepartmentId = selectedDepartment.Id;
            }
            else if (salesman.Departments.Count > 1)
            {
                return "⚠️ هذا المندوب مرتبط بأكثر من قسم، يرجى اختيار القسم.";
            }

            order.RepresentativeName = salesman.Name.Trim();

            if (selectedDepartment == null)
            {
                order.SalesChannel = string.Empty;
                order.SalesDepartment = null;
                return null;
            }

            if (selectedDepartment.Parent != null)
            {
                order.SalesChannel = selectedDepartment.Parent.Description?.Trim() ?? string.Empty;
                order.SalesDepartment = selectedDepartment.Description?.Trim();
            }
            else
            {
                order.SalesChannel = selectedDepartment.Description?.Trim() ?? string.Empty;
                order.SalesDepartment = null;
            }

            return null;
        }


        public sealed class SalesOrderLegalApprovalDto
        {
            public string? LegalCustomerNameImage { get; set; }
            public string? LegalIdentityImage { get; set; }
            public string? LegalSignerRole { get; set; }
            public string? LegalMobileImage { get; set; }
            public string? LegalApprovalDateImage { get; set; }
            public string? LegalSignatureImage { get; set; }
            public string? LegalStampImage { get; set; }
        }

        private static string? CleanText(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var cleaned = value.Trim()
                .Replace("<", string.Empty)
                .Replace(">", string.Empty)
                .Replace("\"", string.Empty)
                .Replace("'", string.Empty);

            return cleaned.Length > maxLength ? cleaned[..maxLength] : cleaned;
        }

        private static readonly HashSet<string> AllowedLegalSignerRoles = new()
        {
            "أصيل عن نفسه",
            "مفوض بالتوقيع",
            "ممثل نظامي للمنشأة"
        };

        private static string? CleanLegalSignerRole(string? value)
        {
            var cleaned = CleanText(value, 50);
            return cleaned != null && AllowedLegalSignerRoles.Contains(cleaned) ? cleaned : null;
        }

        private static string? CleanImageDataUrl(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var text = value.Trim();
            if (text.Length > 450_000) return null;

            var commaIndex = text.IndexOf(',');
            if (commaIndex <= 0 || commaIndex >= text.Length - 1) return null;

            var header = text[..commaIndex].ToLowerInvariant();
            if (header != "data:image/png;base64" &&
                header != "data:image/jpeg;base64" &&
                header != "data:image/jpg;base64")
                return null;

            var payload = text[(commaIndex + 1)..];
            try
            {
                var bytes = Convert.FromBase64String(payload);
                if (bytes.Length > 300_000) return null;
            }
            catch
            {
                return null;
            }

            return text;
        }

        private static void ApplyLegalApproval(SalesOrder target, SalesOrderLegalApprovalDto? source)
        {
            if (source == null) return;

            target.LegalCustomerNameImage = CleanImageDataUrl(source.LegalCustomerNameImage);
            target.LegalIdentityImage = CleanImageDataUrl(source.LegalIdentityImage);
            target.LegalSignerRole = CleanLegalSignerRole(source.LegalSignerRole);
            target.LegalMobileImage = CleanImageDataUrl(source.LegalMobileImage);
            target.LegalApprovalDateImage = CleanImageDataUrl(source.LegalApprovalDateImage);
            target.LegalSignatureImage = CleanImageDataUrl(source.LegalSignatureImage);
            target.LegalStampImage = CleanImageDataUrl(source.LegalStampImage);
        }

        private static void ApplyLegalApproval(SalesOrder target, SalesOrder source)
        {
            if (source == null) return;

            target.LegalCustomerNameImage = CleanImageDataUrl(source.LegalCustomerNameImage);
            target.LegalIdentityImage = CleanImageDataUrl(source.LegalIdentityImage);
            target.LegalSignerRole = CleanLegalSignerRole(source.LegalSignerRole);
            target.LegalMobileImage = CleanImageDataUrl(source.LegalMobileImage);
            target.LegalApprovalDateImage = CleanImageDataUrl(source.LegalApprovalDateImage);
            target.LegalSignatureImage = CleanImageDataUrl(source.LegalSignatureImage);
            target.LegalStampImage = CleanImageDataUrl(source.LegalStampImage);
        }


        private static string NormalizeQuotationNumber(string? value)
        {
            return (value ?? string.Empty).Trim().ToUpperInvariant();
        }

        private async Task<Quotation?> GetAvailableQuotationAsync(string? quotationNumber)
        {
            var number = NormalizeQuotationNumber(quotationNumber);
            if (string.IsNullOrWhiteSpace(number)) return null;

            return await _context.Quotations
                .Include(x => x.Lines)
                .FirstOrDefaultAsync(x => x.QuotationNumber == number);
        }

        public SalesOrderController(InventoryDbContext context)
        {
            _context = context;
        }

        private async Task<Dictionary<string, string>> BuildLiveProductNameMapAsync(
            IEnumerable<string?> productCodes)
        {
            var codes = productCodes
                .Select(x => (x ?? string.Empty).Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (codes.Count == 0)
                return new Dictionary<string, string>();

            var finalProducts = await _context.FinalProducts
                .AsNoTracking()
                .Where(x => codes.Contains(x.Code))
                .Select(x => new FinalProduct
                {
                    Code = x.Code,
                    Name = x.Name
                })
                .ToListAsync();

            return ProductNameResolver.BuildNameMap(finalProducts);
        }

        private static void ApplyLiveProductNames(
            IEnumerable<SalesOrderItem> items,
            Dictionary<string, string> nameMap)
        {
            foreach (var item in items)
            {
                item.OrderCode = (item.OrderCode ?? string.Empty).Trim();
                item.OrderName = ProductNameResolver.Resolve(
                    nameMap,
                    item.OrderCode,
                    item.OrderName ?? string.Empty);
            }
        }

        // =========================
        // POST: api/SalesOrder
        // =========================
        [HttpPost]
        public async Task<IActionResult> CreateOrder([FromBody] SalesOrder order)
        {
            if (order == null)
                return BadRequest("⚠️ بيانات الطلب غير صحيحة.");

            var classificationError = await ResolveSalesClassificationAsync(order);
            if (classificationError != null)
                return BadRequest(classificationError);

            if (order.Items == null || !order.Items.Any())
                return BadRequest("⚠️ يرجى إضافة عناصر للطلب.");

            if (order.Items.Any(x => x.Quantity <= 0))
                return BadRequest("⚠️ يجب أن تكون كمية كل صنف أكبر من صفر، ويمكن إدخال كمية عشرية.");

            // ✅ لازم يكون عندنا عميل: يا CustomerId يا CustomerName يا order.Customer.Name
            var incomingCustomerName =
                order.CustomerName ??
                order.Customer?.Name;

            if (order.CustomerId == null && string.IsNullOrWhiteSpace(incomingCustomerName))
                return BadRequest("⚠️ يرجى إدخال اسم العميل.");

            order.QuotationNumber = string.IsNullOrWhiteSpace(order.QuotationNumber)
                ? null
                : NormalizeQuotationNumber(order.QuotationNumber);

            /*
             * EnableRetryOnFailure is configured in Program.cs, therefore every explicit
             * transaction must run through EF Core's execution strategy. Otherwise MySQL
             * throws:
             * "MySqlRetryingExecutionStrategy does not support user-initiated transactions".
             */
            var executionStrategy = _context.Database.CreateExecutionStrategy();

            try
            {
                return await executionStrategy.ExecuteAsync<IActionResult>(async () =>
                {
                    await using var transaction = await _context.Database.BeginTransactionAsync();

                    try
                    {
                        Quotation? linkedQuotation = null;

                        if (!string.IsNullOrWhiteSpace(order.QuotationNumber))
                        {
                            linkedQuotation = await _context.Quotations
                                .AsTracking()
                                .FirstOrDefaultAsync(x =>
                                    x.QuotationNumber == order.QuotationNumber);

                            if (linkedQuotation == null)
                                return BadRequest("⚠️ رقم عرض السعر غير موجود.");

                            if (linkedQuotation.IsConvertedToSalesOrder)
                                return Conflict("⚠️ تم استخدام عرض السعر مسبقاً في أمر بيع.");
                        }
                        // ✅ تاريخ الإنشاء
                        order.CreationDate = DateTime.UtcNow;

                        // ✅ Normalize snapshot fields
                        order.CustomerName = string.IsNullOrWhiteSpace(order.CustomerName) ? null : order.CustomerName.Trim();
                        order.CustomerExternalCode = string.IsNullOrWhiteSpace(order.CustomerExternalCode) ? null : order.CustomerExternalCode.Trim();
                        order.CustomerMobile = string.IsNullOrWhiteSpace(order.CustomerMobile) ? null : order.CustomerMobile.Trim();
                        order.CustomerAddress = string.IsNullOrWhiteSpace(order.CustomerAddress) ? null : order.CustomerAddress.Trim();

                        ApplyLegalApproval(order, order);

                        // ✅ ربط/إنشاء عميل داخل جدول Customers (عشان يظهر في باقي القوائم)
                        if (order.CustomerId != null && order.CustomerId > 0)
                        {
                            var dbCust = await _context.Customers.FirstOrDefaultAsync(c => c.Id == order.CustomerId.Value);
                            if (dbCust == null)
                                return BadRequest("⚠️ العميل المحدد غير موجود.");

                            // ✅ لو الداتا جاية من Basma (أو Snapshot) وCustomer عندنا ناقص معلومات، حدثها
                            if (!string.IsNullOrWhiteSpace(order.CustomerMobile) && string.IsNullOrWhiteSpace(dbCust.ContactInfo))
                                dbCust.ContactInfo = order.CustomerMobile;
                            if (!string.IsNullOrWhiteSpace(order.CustomerAddress) && string.IsNullOrWhiteSpace(dbCust.Address))
                                dbCust.Address = order.CustomerAddress;

                            order.Customer = dbCust;
                            order.CustomerName = dbCust.Name;

                            // ✅ حفظ Snapshot في نفس أمر البيع (للفاتورة)
                            order.CustomerMobile ??= dbCust.ContactInfo;
                            order.CustomerAddress ??= dbCust.Address;
                        }
                        else
                        {
                            var name = (incomingCustomerName ?? "").Trim();
                            // ممكن يكون العميل موجود بالفعل بنفس الاسم
                            var dbCust = await _context.Customers.FirstOrDefaultAsync(c => c.Name == name);

                            if (dbCust == null)
                            {
                                dbCust = new Customer
                                {
                                    Name = name,
                                    ContactInfo = order.CustomerMobile ?? order.Customer?.ContactInfo ?? string.Empty,
                                    TaxNumber = order.Customer?.TaxNumber,
                                    Address = order.CustomerAddress ?? order.Customer?.Address,
                                    DeliveryLocation = order.Customer?.DeliveryLocation,
                                    Email = order.Customer?.Email
                                };

                                _context.Customers.Add(dbCust);
                                await _context.SaveChangesAsync();
                            }
                            else
                            {
                                // ✅ لو موجود عندنا باسم، وعايزين نكمل بياناته لو ناقصة
                                if (!string.IsNullOrWhiteSpace(order.CustomerMobile) && string.IsNullOrWhiteSpace(dbCust.ContactInfo))
                                    dbCust.ContactInfo = order.CustomerMobile;
                                if (!string.IsNullOrWhiteSpace(order.CustomerAddress) && string.IsNullOrWhiteSpace(dbCust.Address))
                                    dbCust.Address = order.CustomerAddress;
                            }

                            order.CustomerId = dbCust.Id;
                            order.Customer = dbCust;
                            order.CustomerName = dbCust.Name;

                            // ✅ حفظ Snapshot في نفس أمر البيع (للفاتورة)
                            order.CustomerMobile ??= dbCust.ContactInfo;
                            order.CustomerAddress ??= dbCust.Address;
                        }

                        // اسم المنتج مصدره الوحيد FinalProducts حسب الكود.
                        // أي اسم مرسل من الفرونت يتم تجاهله عند وجود المنتج في تكويد المنتج التام.
                        var liveNameMap = await BuildLiveProductNameMapAsync(
                            order.Items.Select(x => x.OrderCode));
                        ApplyLiveProductNames(order.Items, liveNameMap);

                        // ✅ حساب الإجماليات من العناصر
                        decimal subtotal = 0, totalWithTax = 0;
                        foreach (var it in order.Items)
                        {
                            it.Notes ??= "";
                            it.OrderCode ??= "";
                            it.OrderName ??= "";
                            it.Unit ??= "";

                            // ضريبة القيمة المضافة ثابتة 15% لكل بند ولا نعتمد على قيمة مرسلة من الفرونت.
                            it.Tax = 15m;
                            // Discount is a percentage (0..100), consistent with Quotations.
                            it.Discount = Math.Clamp(it.Discount, 0m, 100m);
                            var raw = it.Quantity * it.UnitPrice;
                            var discountAmount = raw * (it.Discount / 100m);
                            var cost = Math.Max(raw - discountAmount, 0m);
                            it.Total = cost + (cost * it.Tax / 100m);

                            subtotal += cost;
                            totalWithTax += it.Total;
                        }

                        order.Subtotal = subtotal;
                        order.TotalWithTax = totalWithTax;

                        // ✅ رقم أمر بيع تسلسلي (لا يعتمد على العميل)
                        var lastOrder = await _context.SalesOrder
                            .OrderByDescending(x => x.OrderNumber)
                            .FirstOrDefaultAsync();

                        order.OrderNumber = (lastOrder?.OrderNumber ?? 0) + 1;

                        _context.SalesOrder.Add(order);
                        await _context.SaveChangesAsync();

                        if (linkedQuotation != null)
                        {
                            linkedQuotation.IsConvertedToSalesOrder = true;
                            linkedQuotation.SalesOrderId = order.Id;
                            linkedQuotation.ConvertedAt = DateTime.UtcNow;
                            linkedQuotation.UpdatedAt = DateTime.UtcNow;
                            await _context.SaveChangesAsync();
                        }

                        await transaction.CommitAsync();
                        return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order);
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                });
            }
            catch (DbUpdateException ex)
            {
                var details = ex.InnerException?.Message ?? ex.Message;
                return StatusCode(500, $"❌ خطأ في حفظ أمر البيع: {details}");
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"❌ خطأ داخلي: {ex.Message}");
            }
        }

        // =========================
        // GET: api/SalesOrder/{id}
        // =========================
        [HttpGet("{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            var order = await _context.SalesOrder
                .AsNoTracking()
                .Include(o => o.Customer)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            var liveNameMap = await BuildLiveProductNameMapAsync(
                order.Items.Select(x => x.OrderCode));

            return Ok(new
            {
                order.Id,
                order.OrderNumber,
                order.QuotationNumber,
                order.RepresentativeName,
                order.SalesmanId,
                order.SalesDepartmentId,
                order.SalesChannel,
                order.SalesDepartment,
                order.ExpirationDate,
                order.CreationDate,
                order.PaymentTerms,
                order.PaymentMethod,
                Customer = order.Customer, // للعرض فقط
                order.CustomerName,
                order.CustomerExternalCode,
                order.CustomerMobile,
                order.CustomerAddress,
                order.LegalCustomerNameImage,
                order.LegalIdentityImage,
                order.LegalSignerRole,
                order.LegalMobileImage,
                order.LegalApprovalDateImage,
                order.LegalSignatureImage,
                order.LegalStampImage,
                Items = order.Items.Select(i => new
                {
                    i.Id,
                    OrderName = ProductNameResolver.Resolve(
                        liveNameMap,
                        i.OrderCode ?? string.Empty,
                        i.OrderName ?? string.Empty),
                    i.OrderCode,
                    i.Unit,
                    i.Quantity,
                    i.UnitPrice,
                    i.Discount,
                    i.Tax,
                    i.Total,
                    i.Notes,
                    i.Drawing
                }),
                order.Subtotal,
                order.TotalWithTax
            });
        }

        // =========================
        // GET: api/SalesOrder
        // =========================
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            // Lightweight list endpoint: do not return large Base64 drawings or
            // legal signature images for every order.
            var orders = await _context.SalesOrder
                .AsNoTracking()
                .OrderBy(o => o.OrderNumber)
                .Select(o => new
                {
                    o.Id,
                    o.OrderNumber,
                    o.QuotationNumber,
                    o.RepresentativeName,
                    o.SalesmanId,
                    o.SalesDepartmentId,
                    o.SalesChannel,
                    o.SalesDepartment,
                    o.ExpirationDate,
                    o.CreationDate,
                    o.PaymentTerms,
                    o.PaymentMethod,
                    o.CustomerId,
                    Customer = o.Customer == null
                        ? null
                        : new
                        {
                            o.Customer.Id,
                            o.Customer.Name,
                            o.Customer.ContactInfo,
                            o.Customer.Address
                        },
                    o.CustomerName,
                    o.CustomerExternalCode,
                    o.CustomerMobile,
                    o.CustomerAddress,
                    o.Subtotal,
                    o.TotalWithTax
                })
                .ToListAsync();

            return Ok(orders);
        }

        // =========================
        // PUT: api/SalesOrder/{id}
        // =========================
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateOrder(int id, [FromBody] SalesOrder updatedOrder)
        {
            var existing = await _context.SalesOrder
                .Include(o => o.Customer)
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (existing == null) return NotFound();

            // Business rule: the assigned salesman is immutable after creation.
            // An order owner may edit the order data, but cannot transfer it to another salesman.
            if (existing.SalesmanId.HasValue && existing.SalesmanId.Value > 0)
            {
                if (!updatedOrder.SalesmanId.HasValue || updatedOrder.SalesmanId.Value != existing.SalesmanId.Value)
                    return Conflict("⚠️ لا يمكن تغيير المندوب بعد إنشاء أمر البيع. يمكنك تعديل باقي بيانات الأمر فقط.");
            }
            else if (!string.Equals(
                (existing.RepresentativeName ?? string.Empty).Trim(),
                (updatedOrder.RepresentativeName ?? string.Empty).Trim(),
                StringComparison.OrdinalIgnoreCase))
            {
                return Conflict("⚠️ لا يمكن تغيير المندوب بعد إنشاء أمر البيع.");
            }

            if (updatedOrder.Items == null || !updatedOrder.Items.Any())
                return BadRequest("⚠️ يرجى إضافة عناصر للطلب.");

            if (updatedOrder.Items.Any(x => x.Quantity <= 0))
                return BadRequest("⚠️ يجب أن تكون كمية كل صنف أكبر من صفر، ويمكن إدخال كمية عشرية.");

            var classificationError = await ResolveSalesClassificationAsync(updatedOrder);
            if (classificationError != null)
                return BadRequest(classificationError);

            // RepresentativeName / SalesmanId intentionally remain unchanged during update.
            existing.SalesDepartmentId = updatedOrder.SalesDepartmentId;
            existing.SalesChannel = updatedOrder.SalesChannel;
            existing.SalesDepartment = updatedOrder.SalesDepartment;
            existing.ExpirationDate = updatedOrder.ExpirationDate;
            existing.Notes = updatedOrder.Notes ?? "";
            existing.PaymentTerms = updatedOrder.PaymentTerms ?? "";
            existing.PaymentMethod = updatedOrder.PaymentMethod ?? "";
            var normalizedQuotationNumber = NormalizeQuotationNumber(updatedOrder.QuotationNumber);
            if (!string.IsNullOrWhiteSpace(normalizedQuotationNumber))
            {
                var quotation = await _context.Quotations.FirstOrDefaultAsync(x => x.QuotationNumber == normalizedQuotationNumber);
                if (quotation == null)
                    return BadRequest("⚠️ رقم عرض السعر غير موجود.");

                if (quotation.IsConvertedToSalesOrder && quotation.SalesOrderId != existing.Id)
                    return Conflict("⚠️ تم استخدام عرض السعر مسبقاً في أمر بيع آخر.");
            }
            existing.QuotationNumber = string.IsNullOrWhiteSpace(normalizedQuotationNumber)
                ? null
                : normalizedQuotationNumber;

            // ✅ snapshot fields
            existing.CustomerExternalCode = string.IsNullOrWhiteSpace(updatedOrder.CustomerExternalCode) ? null : updatedOrder.CustomerExternalCode.Trim();
            existing.CustomerName = string.IsNullOrWhiteSpace(updatedOrder.CustomerName) ? existing.CustomerName : updatedOrder.CustomerName.Trim();
            existing.CustomerMobile = string.IsNullOrWhiteSpace(updatedOrder.CustomerMobile) ? existing.CustomerMobile : updatedOrder.CustomerMobile.Trim();
            existing.CustomerAddress = string.IsNullOrWhiteSpace(updatedOrder.CustomerAddress) ? existing.CustomerAddress : updatedOrder.CustomerAddress.Trim();

            ApplyLegalApproval(existing, updatedOrder);

            // ✅ تحديث العميل: لو جالك CustomerId (قائمة) أو اسم يدوي
            var incomingCustomerName =
                updatedOrder.CustomerName ??
                updatedOrder.Customer?.Name;

            if (updatedOrder.CustomerId != null && updatedOrder.CustomerId > 0)
            {
                var dbCust = await _context.Customers.FirstOrDefaultAsync(c => c.Id == updatedOrder.CustomerId.Value);
                if (dbCust == null) return BadRequest("⚠️ العميل المحدد غير موجود.");

                // ✅ كمل بيانات العميل لو ناقصة
                if (!string.IsNullOrWhiteSpace(existing.CustomerMobile) && string.IsNullOrWhiteSpace(dbCust.ContactInfo))
                    dbCust.ContactInfo = existing.CustomerMobile;
                if (!string.IsNullOrWhiteSpace(existing.CustomerAddress) && string.IsNullOrWhiteSpace(dbCust.Address))
                    dbCust.Address = existing.CustomerAddress;

                existing.CustomerId = dbCust.Id;
                existing.Customer = dbCust;
                existing.CustomerName = dbCust.Name;
            }
            else if (!string.IsNullOrWhiteSpace(incomingCustomerName))
            {
                var name = incomingCustomerName.Trim();
                var dbCust = await _context.Customers.FirstOrDefaultAsync(c => c.Name == name);

                if (dbCust == null)
                {
                    dbCust = new Customer
                    {
                        Name = name,
                        ContactInfo = existing.CustomerMobile ?? updatedOrder.Customer?.ContactInfo ?? string.Empty,
                        TaxNumber = updatedOrder.Customer?.TaxNumber,
                        Address = existing.CustomerAddress ?? updatedOrder.Customer?.Address,
                        DeliveryLocation = updatedOrder.Customer?.DeliveryLocation,
                        Email = updatedOrder.Customer?.Email
                    };
                    _context.Customers.Add(dbCust);
                    await _context.SaveChangesAsync();
                }
                else
                {
                    if (!string.IsNullOrWhiteSpace(existing.CustomerMobile) && string.IsNullOrWhiteSpace(dbCust.ContactInfo))
                        dbCust.ContactInfo = existing.CustomerMobile;
                    if (!string.IsNullOrWhiteSpace(existing.CustomerAddress) && string.IsNullOrWhiteSpace(dbCust.Address))
                        dbCust.Address = existing.CustomerAddress;
                }

                existing.CustomerId = dbCust.Id;
                existing.Customer = dbCust;
                existing.CustomerName = dbCust.Name;
            }

            // ✅ لو ما اتبعتش Snapshot، خده من Customer relation
            existing.CustomerMobile ??= existing.Customer?.ContactInfo;
            existing.CustomerAddress ??= existing.Customer?.Address;

            // حذف العناصر القديمة
            _context.SalesOrderItem.RemoveRange(existing.Items);

            // اسم المنتج مصدره الوحيد FinalProducts حسب الكود.
            var liveNameMap = await BuildLiveProductNameMapAsync(
                updatedOrder.Items.Select(x => x.OrderCode));
            ApplyLiveProductNames(updatedOrder.Items, liveNameMap);

            // إنشاء العناصر الجديدة + حساب الإجمالي
            decimal subtotal = 0, totalWithTax = 0;

            var newItems = updatedOrder.Items.Select(it =>
            {
                it.Notes ??= "";
                it.OrderCode ??= "";
                it.OrderName ??= "";
                it.Unit ??= "";

                // ضريبة القيمة المضافة ثابتة 15% لكل بند ولا نعتمد على قيمة مرسلة من الفرونت.
                it.Tax = 15m;
                // Discount is a percentage (0..100), consistent with Quotations.
                it.Discount = Math.Clamp(it.Discount, 0m, 100m);
                var raw = it.Quantity * it.UnitPrice;
                var discountAmount = raw * (it.Discount / 100m);
                var cost = Math.Max(raw - discountAmount, 0m);
                var total = cost + (cost * it.Tax / 100m);

                subtotal += cost;
                totalWithTax += total;

                return new SalesOrderItem
                {
                    OrderName = it.OrderName,
                    OrderCode = it.OrderCode,
                    Unit = it.Unit,
                    Quantity = it.Quantity,
                    UnitPrice = it.UnitPrice,
                    Discount = it.Discount,
                    Tax = it.Tax,
                    Total = total,
                    Notes = it.Notes,
                    Drawing = it.Drawing
                };
            }).ToList();

            existing.Items = newItems;
            existing.Subtotal = subtotal;
            existing.TotalWithTax = totalWithTax;

            await _context.SaveChangesAsync();
            return Ok(existing);
        }


        // =========================
        // PUT: api/SalesOrder/{id}/legal
        // يحفظ بيانات الإقرار القانوني فقط بدون تعديل بنود أمر البيع
        // =========================
        [HttpPut("{id}/legal")]
        public async Task<IActionResult> UpdateLegalApproval(int id, [FromBody] SalesOrderLegalApprovalDto dto)
        {
            var existing = await _context.SalesOrder.FirstOrDefaultAsync(o => o.Id == id);
            if (existing == null) return NotFound(new { success = false, data = "أمر البيع غير موجود." });

            ApplyLegalApproval(existing, dto);
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                data = new
                {
                    existing.Id,
                    existing.LegalCustomerNameImage,
                    existing.LegalIdentityImage,
                    existing.LegalSignerRole,
                    existing.LegalMobileImage,
                    existing.LegalApprovalDateImage,
                    existing.LegalSignatureImage,
                    existing.LegalStampImage
                }
            });
        }

        // =========================
        // DELETE: api/SalesOrder/{id}
        // =========================
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteOrder(int id)
        {
            var order = await _context.SalesOrder
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();

            _context.SalesOrderItem.RemoveRange(order.Items);
            _context.SalesOrder.Remove(order);
            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}