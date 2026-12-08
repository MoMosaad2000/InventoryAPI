// Controllers/FurnitureDeliveryVoucherController.cs
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;
using InventoryAPI.Data;
using InventoryAPI.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InventoryAPI.Controllers
{
    public sealed class FlexibleStringConverter : JsonConverter<string>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            return reader.TokenType switch
            {
                JsonTokenType.String => reader.GetString(),
                JsonTokenType.Number => reader.TryGetInt64(out var integer)
                    ? integer.ToString()
                    : reader.GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture),
                JsonTokenType.True => "true",
                JsonTokenType.False => "false",
                JsonTokenType.Null => string.Empty,
                _ => throw new JsonException("القيمة النصية المرسلة غير صحيحة.")
            };
        }

        public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }

    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class FurnitureDeliveryVoucherController : ControllerBase
    {
        private readonly InventoryDbContext _context;

        public FurnitureDeliveryVoucherController(InventoryDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] JsonElement body)
        {
            FurnitureDeliveryVoucher? voucher;

            try
            {
                voucher = JsonSerializer.Deserialize<FurnitureDeliveryVoucher>(
                    body.GetRawText(),
                    CreateVoucherJsonOptions());
            }
            catch (JsonException ex)
            {
                return BadRequest(new
                {
                    success = false,
                    data = $"تعذر قراءة بيانات السند. يوجد حقل بقيمة أو نوع غير صحيح. التفاصيل: {ex.Message}"
                });
            }

            var validation = ValidateVoucher(voucher);
            if (validation != null)
                return BadRequest(new { success = false, data = validation });

            try
            {
                voucher!.Id = 0;
                voucher.CreatedAt = DateTime.UtcNow;
                voucher.UpdatedAt = null;
                voucher.VoucherDate = NormalizeDate(voucher.VoucherDate);
                voucher.ReceiverDate = voucher.ReceiverDate.HasValue
                    ? NormalizeDate(voucher.ReceiverDate.Value)
                    : null;

                voucher.CustomerCode = Clean(voucher.CustomerCode);
                voucher.CustomerName = Clean(voucher.CustomerName);
                voucher.CustomerMobile = Clean(voucher.CustomerMobile);
                voucher.CustomerAddress = Clean(voucher.CustomerAddress);
                voucher.ReceiverName = Clean(voucher.ReceiverName, 150);
                voucher.ReceiverRole = CleanRole(voucher.ReceiverRole);
                voucher.ReceiverFullNameDrawing = CleanBase64Image(voucher.ReceiverFullNameDrawing);
                voucher.ReceiverIdentityDrawing = CleanBase64Image(voucher.ReceiverIdentityDrawing);
                voucher.ReceiverDeliveryDateTimeDrawing = CleanBase64Image(voucher.ReceiverDeliveryDateTimeDrawing);
                voucher.ReceiverMobileDrawing = CleanBase64Image(voucher.ReceiverMobileDrawing);
                voucher.ReceiverSignature = CleanBase64Image(voucher.ReceiverSignature);

                voucher.VoucherNumber = await GenerateVoucherNumberAsync();

                NormalizeItems(voucher.Items);

                _context.FurnitureDeliveryVouchers.Add(voucher);
                await _context.SaveChangesAsync();

                return CreatedAtAction(
                    nameof(GetById),
                    new { id = voucher.Id },
                    new { success = true, data = voucher });
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    data = $"حدث خطأ أثناء حفظ السند في قاعدة البيانات. {ex.InnerException?.Message ?? ex.Message}"
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new
                {
                    success = false,
                    data = $"حدث خطأ داخلي أثناء حفظ سند التسليم. {ex.Message}"
                });
            }
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] FurnitureDeliveryVoucher updated)
        {
            var existing = await _context.FurnitureDeliveryVouchers
                .Include(x => x.Items)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (existing == null) return NotFound("⚠️ سند التسليم غير موجود.");

            var validation = ValidateVoucher(updated);
            if (validation != null) return BadRequest(validation);

            existing.SalesOrderId = updated.SalesOrderId;
            existing.SalesOrderNumber = updated.SalesOrderNumber;
            existing.VoucherDate = NormalizeDate(updated.VoucherDate);
            existing.CustomerCode = Clean(updated.CustomerCode);
            existing.CustomerName = Clean(updated.CustomerName);
            existing.CustomerMobile = Clean(updated.CustomerMobile);
            existing.CustomerAddress = Clean(updated.CustomerAddress);
            existing.ReceiverName = Clean(updated.ReceiverName, 150);
            existing.ReceiverDate = updated.ReceiverDate.HasValue
                ? NormalizeDate(updated.ReceiverDate.Value)
                : null;
            existing.ReceiverRole = CleanRole(updated.ReceiverRole);
            existing.ReceiverFullNameDrawing = CleanBase64Image(updated.ReceiverFullNameDrawing);
            existing.ReceiverIdentityDrawing = CleanBase64Image(updated.ReceiverIdentityDrawing);
            existing.ReceiverDeliveryDateTimeDrawing = CleanBase64Image(updated.ReceiverDeliveryDateTimeDrawing);
            existing.ReceiverMobileDrawing = CleanBase64Image(updated.ReceiverMobileDrawing);
            existing.ReceiverSignature = CleanBase64Image(updated.ReceiverSignature);
            existing.UpdatedAt = DateTime.UtcNow;

            _context.FurnitureDeliveryVoucherItems.RemoveRange(existing.Items);

            NormalizeItems(updated.Items);
            existing.Items = updated.Items;

            await _context.SaveChangesAsync();
            return Ok(existing);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            var voucher = await _context.FurnitureDeliveryVouchers
                .Include(x => x.Items.OrderBy(i => i.Serial))
                .FirstOrDefaultAsync(x => x.Id == id);

            if (voucher == null) return NotFound("⚠️ سند التسليم غير موجود.");
            return Ok(voucher);
        }

        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? voucherNumber,
            [FromQuery] int? salesOrderNumber,
            [FromQuery] string? customerName)
        {
            var query = _context.FurnitureDeliveryVouchers
                .Include(x => x.Items)
                .AsNoTracking()
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(voucherNumber))
            {
                var v = voucherNumber.Trim();
                query = query.Where(x => x.VoucherNumber.Contains(v));
            }

            if (salesOrderNumber.HasValue)
            {
                query = query.Where(x => x.SalesOrderNumber == salesOrderNumber.Value);
            }

            if (!string.IsNullOrWhiteSpace(customerName))
            {
                var c = customerName.Trim();
                query = query.Where(x => x.CustomerName.Contains(c));
            }

            var list = await query
                .OrderByDescending(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.VoucherNumber,
                    x.SalesOrderNumber,
                    x.VoucherDate,
                    x.CustomerCode,
                    x.CustomerName,
                    x.CustomerMobile,
                    x.CustomerAddress,
                    x.ReceiverName,
                    x.ReceiverDate,
                    x.ReceiverRole,
                    ItemsCount = x.Items.Count,
                    TotalQuantity = x.Items.Sum(i => i.Quantity),
                    TotalPrice = x.Items.Sum(i => i.TotalPrice)
                })
                .ToListAsync();

            return Ok(list);
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var voucher = await _context.FurnitureDeliveryVouchers.FindAsync(id);
            if (voucher == null) return NotFound("⚠️ سند التسليم غير موجود.");

            _context.FurnitureDeliveryVouchers.Remove(voucher);
            await _context.SaveChangesAsync();

            return Ok(new { message = "✅ تم حذف سند التسليم بنجاح." });
        }

        private static JsonSerializerOptions CreateVoucherJsonOptions()
        {
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                NumberHandling = JsonNumberHandling.AllowReadingFromString
            };

            options.Converters.Add(new FlexibleStringConverter());
            return options;
        }

        private static string? ValidateVoucher(FurnitureDeliveryVoucher? voucher)
        {
            if (voucher == null) return "⚠️ بيانات سند التسليم غير صحيحة.";
            if (string.IsNullOrWhiteSpace(voucher.CustomerName)) return "⚠️ اختر اسم العميل.";
            if (!string.IsNullOrWhiteSpace(voucher.ReceiverRole) && !AllowedReceiverRoles.Contains(voucher.ReceiverRole.Trim()))
                return "⚠️ صفة المستلم غير صحيحة.";
            if (!IsSafeBase64Image(voucher.ReceiverFullNameDrawing) ||
                !IsSafeBase64Image(voucher.ReceiverIdentityDrawing) ||
                !IsSafeBase64Image(voucher.ReceiverDeliveryDateTimeDrawing) ||
                !IsSafeBase64Image(voucher.ReceiverMobileDrawing) ||
                !IsSafeBase64Image(voucher.ReceiverSignature))
                return "⚠️ بيانات التوقيع أو الكتابة اليدوية غير صحيحة.";
            if (voucher.Items == null || !voucher.Items.Any()) return "⚠️ أضف صنف واحد على الأقل.";

            foreach (var item in voucher.Items)
            {
                if (string.IsNullOrWhiteSpace(item.ProductCode)) return "⚠️ كود المنتج مطلوب لكل صف.";
                if (string.IsNullOrWhiteSpace(item.ProductName)) return "⚠️ اسم المنتج مطلوب لكل صف.";
                if (item.Quantity <= 0) return "⚠️ الكمية يجب أن تكون أكبر من صفر.";
            }

            return null;
        }

        private static void NormalizeItems(List<FurnitureDeliveryVoucherItem> items)
        {
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                item.Id = 0;
                item.FurnitureDeliveryVoucher = null;
                item.Serial = i + 1;
                item.ProductCode = Clean(item.ProductCode, 80);
                item.ProductName = Clean(item.ProductName, 200);
                item.Notes = Clean(item.Notes, 500);
                item.NotesDrawing = CleanBase64Image(item.NotesDrawing);
                item.UnitPrice = item.UnitPrice < 0 ? 0 : item.UnitPrice;
                item.TotalPrice = item.Quantity * item.UnitPrice;
            }
        }

        private async Task<string> GenerateVoucherNumberAsync()
        {
            var year = DateTime.UtcNow.Year;
            var prefix = $"FD-{year}-";

            var lastVoucherNumber = await _context.FurnitureDeliveryVouchers
                .AsNoTracking()
                .Where(x => x.VoucherNumber.StartsWith(prefix))
                .OrderByDescending(x => x.Id)
                .Select(x => x.VoucherNumber)
                .FirstOrDefaultAsync();

            var next = 1;

            if (!string.IsNullOrWhiteSpace(lastVoucherNumber))
            {
                var lastPart = lastVoucherNumber.Replace(prefix, string.Empty);
                if (int.TryParse(lastPart, out var parsedNumber))
                {
                    next = parsedNumber + 1;
                }
            }

            return $"{prefix}{next:D6}";
        }

        private static readonly HashSet<string> AllowedReceiverRoles = new(StringComparer.OrdinalIgnoreCase)
        {
            "العميل نفسه",
            "وكيل شرعي",
            "مفوض بالاستلام"
        };

        private static string Clean(string? value, int maxLength = 250)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;

            var clean = value
                .Replace("<", string.Empty)
                .Replace(">", string.Empty)
                .Replace("\\0", string.Empty)
                .Trim();

            return clean.Length > maxLength ? clean[..maxLength] : clean;
        }

        private static string CleanRole(string? value)
        {
            var role = Clean(value, 50);
            return AllowedReceiverRoles.Contains(role) ? role : string.Empty;
        }

        private static bool IsSafeBase64Image(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return true;

            var trimmed = value.Trim();

            // 1.5MB تقريباً كحد أقصى للصورة الواحدة حتى لا يتم استغلال ال API برفع payload ضخم
            if (trimmed.Length > 1_500_000) return false;

            return trimmed.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase);
        }

        private static string? CleanBase64Image(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;

            var trimmed = value.Trim();

            return IsSafeBase64Image(trimmed) ? trimmed : null;
        }

        private static DateTime NormalizeDate(DateTime date)
        {
            return date.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(date, DateTimeKind.Utc)
                : date.ToUniversalTime();
        }
    }
}
