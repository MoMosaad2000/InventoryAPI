using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace InventoryAPI.Controllers
{
    [Authorize]
    [HasPermission("sales:technical-specifications")]
    [ApiController]
    [Route("api/[controller]")]
    public class CustomerTechnicalSpecificationsController : ControllerBase
    {
        private readonly InventoryDbContext _db;
        private readonly IConfiguration _configuration;

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".pdf", ".doc", ".docx", ".xls", ".xlsx"
        };

        public CustomerTechnicalSpecificationsController(InventoryDbContext db, IConfiguration configuration)
        {
            _db = db;
            _configuration = configuration;
        }

        // Read-only diagnostic: inherits the controller authentication and permission.
        [HttpGet("clock-check")]
        [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
        public IActionResult CheckClock()
        {
            var utc = DateTimeOffset.UtcNow;

            return Ok(new
            {
                utc = utc.ToString("O"),
                saudi = utc.ToOffset(TimeSpan.FromHours(3)).ToString("O"),
                serverLocal = utc.ToLocalTime().ToString("O"),
                serverTimeZone = TimeZoneInfo.Local.Id
            });
        }

        // Temporary response-only correction for the verified +3-hour host clock error.
        // Keep stored timestamps and write paths unchanged to avoid mixing clock bases.
        // Revisit this correction and historical data if the host clock is fixed.
        private const double ServerClockAheadHours = 3;

        private static DateTime CorrectTimestamp(DateTime value) =>
            DateTime.SpecifyKind(value.AddHours(-ServerClockAheadHours), DateTimeKind.Utc);

        private static DateTime? CorrectTimestamp(DateTime? value) =>
            value.HasValue ? CorrectTimestamp(value.Value) : (DateTime?)null;

        private int CurrentUserId =>
            int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

        private bool IsOwner(CustomerTechnicalSpecification x) =>
            CurrentUserId > 0 && x.CreatedByUserId == CurrentUserId;

        public sealed class AnswerAdditionDto
        {
            public int QuestionNumber { get; set; }
            public string? Answer { get; set; }
        }

        public sealed class UpsertDto
        {
            // This is the SALES ORDER number, not the technical request sequence.
            public int? AnswerRevision { get; set; }
            public List<AnswerAdditionDto>? AnswerAdditions { get; set; }
            public int OrderNumber { get; set; }
            public int SalesmanId { get; set; }
            public string? Answer01 { get; set; }
            public string? Answer02 { get; set; }
            public string? Answer03 { get; set; }
            public string? Answer04 { get; set; }
            public string? Answer05 { get; set; }
            public string? Answer06 { get; set; }
            public string? Answer07 { get; set; }
            public string? Answer08 { get; set; }
            public string? Answer09 { get; set; }
            public string? Answer10 { get; set; }
            public string? Answer11 { get; set; }
            public string? Answer12 { get; set; }
            public string? Answer13 { get; set; }
            public string? Answer14 { get; set; }
            public string? Answer15 { get; set; }
            public string? SignatureDataUrl { get; set; }
        }

        // GET api/CustomerTechnicalSpecifications?requestNumber=2&salesOrderNumber=58
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] int? requestNumber,
            [FromQuery] int? salesOrderNumber,
            [FromQuery] int? orderNumber = null)
        {
            await EnsureLegacyRequestNumbersAsync();

            // orderNumber remains as a backward-compatible alias for the old frontend.
            salesOrderNumber ??= orderNumber;

            var query = _db.CustomerTechnicalSpecifications
                .AsNoTracking()
                .AsQueryable();

            if (requestNumber.HasValue)
                query = query.Where(x => x.RequestNumber == requestNumber.Value);

            if (salesOrderNumber.HasValue)
                query = query.Where(x => x.OrderNumber == salesOrderNumber.Value);

            var rows = await query
                .OrderBy(x => x.RequestNumber)
                .ThenBy(x => x.Id)
                .Select(x => new
                {
                    x.Id,
                    x.RequestNumber,
                    x.OrderNumber,
                    x.RepresentativeName,
                    CreatedAt = CorrectTimestamp(x.CreatedAt),
                    UpdatedAt = CorrectTimestamp(x.UpdatedAt),
                    x.IsFinalized,
                    FinalizedAt = CorrectTimestamp(x.FinalizedAt),
                    x.CreatedByUserId,
                    CreatedByUsername = x.CreatedByUser != null ? x.CreatedByUser.Username : null,
                    NoteCount = x.Notes.Count,
                    OpenClarificationCount = x.Notes.Count(n => n.RequiresClarification && n.ResolvedAt == null),
                    x.SignatureDataUrl,
                    CanEdit = x.CreatedByUserId == CurrentUserId && !x.IsFinalized
                })
                .ToListAsync();

            return Ok(rows);
        }

        [HttpGet("next-request-number")]
        public async Task<IActionResult> GetNextRequestNumber()
        {
            await EnsureLegacyRequestNumbersAsync();
            var next = await CalculateNextRequestNumberAsync();
            return Ok(new { requestNumber = next });
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetById(int id)
        {
            await EnsureLegacyRequestNumbersAsync();

            var x = await _db.CustomerTechnicalSpecifications
                .AsNoTracking()
                .Include(v => v.Notes)
                .Include(v => v.AnswerHistory)
                .Include(v => v.Attachments)
                .Include(v => v.CreatedByUser)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (x == null)
                return NotFound(new { message = "المواصفات الفنية غير موجودة." });

            return Ok(ToDetails(x));
        }

        // Lookup by SALES ORDER number.
        [HttpGet("by-order/{orderNumber:int}")]
        public async Task<IActionResult> GetByOrderNumber(int orderNumber)
        {
            await EnsureLegacyRequestNumbersAsync();

            var x = await _db.CustomerTechnicalSpecifications
                .AsNoTracking()
                .Include(v => v.Notes)
                .Include(v => v.AnswerHistory)
                .Include(v => v.Attachments)
                .Include(v => v.CreatedByUser)
                .FirstOrDefaultAsync(v => v.OrderNumber == orderNumber);

            if (x == null)
                return NotFound(new { message = "لا توجد مواصفات فنية لرقم أمر البيع المطلوب." });

            return Ok(ToDetails(x));
        }

        [HttpGet("by-request/{requestNumber:int}")]
        public async Task<IActionResult> GetByRequestNumber(int requestNumber)
        {
            await EnsureLegacyRequestNumbersAsync();

            var x = await _db.CustomerTechnicalSpecifications
                .AsNoTracking()
                .Include(v => v.Notes)
                .Include(v => v.AnswerHistory)
                .Include(v => v.Attachments)
                .Include(v => v.CreatedByUser)
                .FirstOrDefaultAsync(v => v.RequestNumber == requestNumber);

            if (x == null)
                return NotFound(new { message = "رقم طلب المواصفات الفنية غير موجود." });

            return Ok(ToDetails(x));
        }

        [HttpPost]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 50 * 1024 * 1024)]
        public async Task<IActionResult> Create(
            [FromForm] string payload,
            [FromForm] List<IFormFile>? files)
        {
            if (CurrentUserId <= 0)
                return Unauthorized();

            var dto = Deserialize(payload);
            if (dto == null)
                return BadRequest(new { message = "بيانات الطلب غير صحيحة." });

            if (dto.AnswerAdditions?.Count > 0)
                return BadRequest(new { message = "عند إنشاء الطلب اكتب الإجابات في الخانات الأساسية أولاً." });
            var validation = await ValidateAndResolveAsync(dto);
            if (validation.Error != null)
                return BadRequest(new { message = validation.Error });

            if (await _db.CustomerTechnicalSpecifications.AnyAsync(x => x.SalesOrderId == validation.Order!.Id))
                return Conflict(new { message = "يوجد سجل مواصفات فنية بالفعل لأمر البيع هذا." });

            var signatureValidation = ValidateSignature(dto.SignatureDataUrl);
            if (signatureValidation.Error != null)
                return BadRequest(new { message = signatureValidation.Error });

            var fileValidationError = ValidateFiles(files);
            if (fileValidationError != null)
                return BadRequest(new { message = fileValidationError });

            await EnsureLegacyRequestNumbersAsync();

            // The server is authoritative for RequestNumber.
            // It deliberately uses the smallest missing positive number, so deleting #2
            // manually from the DB means the next created request becomes #2 again.
            var requestNumber = await CalculateNextRequestNumberAsync();

            var entity = new CustomerTechnicalSpecification
            {
                RequestNumber = requestNumber,
                SalesOrderId = validation.Order!.Id,
                OrderNumber = validation.Order.OrderNumber,
                SalesmanId = validation.Salesman!.Id,
                RepresentativeName = validation.Salesman.Name.Trim(),
                SignatureDataUrl = signatureValidation.Value!,
                CreatedByUserId = CurrentUserId,
                CreatedAt = DateTime.UtcNow
            };

            ApplyAnswers(entity, dto);
            var author = await CurrentUsernameAsync();
            var initialAnswers = Answers(dto).ToArray();
            for (var i = 0; i < initialAnswers.Length; i++)
                if (Clean(initialAnswers[i]) is string answer)
                    entity.AnswerHistory.Add(NewAnswer(i + 1, answer, author, entity.CreatedAt, true));

            _db.CustomerTechnicalSpecifications.Add(entity);

            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateException ex) when (IsDuplicateRequestNumber(ex))
            {
                // Very rare concurrent-create race. Do not return a misleading 500.
                _db.Entry(entity).State = EntityState.Detached;
                return Conflict(new { message = "تم إنشاء طلب آخر في نفس اللحظة. اضغط حفظ مرة أخرى للحصول على الرقم التسلسلي التالي." });
            }

            var savedPhysicalFiles = new List<string>();
            try
            {
                await SaveFilesAsync(entity, files, savedPhysicalFiles);
                await _db.SaveChangesAsync();
            }
            catch
            {
                foreach (var stored in savedPhysicalFiles)
                    DeletePhysicalFile(stored);

                _db.RemoveRange(entity.AnswerHistory);
                _db.CustomerTechnicalSpecifications.Remove(entity);
                await _db.SaveChangesAsync();
                throw;
            }

            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, ToDetails(entity));
        }

        [HttpPut("{id:int}")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        [RequestFormLimits(MultipartBodyLengthLimit = 50 * 1024 * 1024)]
        public async Task<IActionResult> Update(
            int id,
            [FromForm] string payload,
            [FromForm] List<IFormFile>? files)
        {
            var entity = await _db.CustomerTechnicalSpecifications
                .Include(x => x.Notes)
                .Include(x => x.AnswerHistory)
                .Include(x => x.CreatedByUser)
                .Include(x => x.Attachments)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (entity == null)
                return NotFound(new { message = "المواصفات الفنية غير موجودة." });

            if (!IsOwner(entity))
                return StatusCode(403, new { message = "التعديل مسموح فقط للمستخدم الذي أنشأ الطلب." });

            if (entity.IsFinalized)
                return Conflict(new { message = "تم الغلق النهائي لهذا الطلب ولا يمكن تعديله." });

            var dto = Deserialize(payload);
            if (dto == null)
                return BadRequest(new { message = "بيانات الطلب غير صحيحة." });

            // Business rule: the salesman is immutable after creation.
            // Enforced server-side so a crafted request cannot transfer work
            // from one salesman to another.
            if (dto.SalesmanId != entity.SalesmanId)
            {
                return Conflict(new
                {
                    message = "لا يمكن تغيير اسم المندوب بعد إنشاء الطلب. الطلب مرتبط بالمندوب الأصلي ولا يمكن تحويله لمندوب آخر."
                });
            }

            var validation = await ValidateAndResolveAsync(dto);
            if (validation.Error != null)
                return BadRequest(new { message = validation.Error });

            var duplicate = await _db.CustomerTechnicalSpecifications
                .AnyAsync(x => x.Id != id && x.SalesOrderId == validation.Order!.Id);

            if (duplicate)
                return Conflict(new { message = "يوجد سجل مواصفات فنية بالفعل لأمر البيع هذا." });

            // Required on EVERY save, including update. This also fixes legacy unsigned rows:
            // open the old row, sign it, then save normally.
            var signatureValidation = ValidateSignature(dto.SignatureDataUrl);
            if (signatureValidation.Error != null)
                return BadRequest(new { message = signatureValidation.Error });

            var fileValidationError = ValidateFiles(files);
            if (fileValidationError != null)
                return BadRequest(new { message = fileValidationError });

            entity.SalesOrderId = validation.Order!.Id;
            entity.OrderNumber = validation.Order.OrderNumber;
            // SalesmanId is intentionally NOT changed during update.
            // Keep the live name synchronized from the original salesman record only.
            entity.RepresentativeName = validation.Salesman!.Name.Trim();
            entity.SignatureDataUrl = signatureValidation.Value!;
            entity.UpdatedAt = DateTime.UtcNow;
            var supplied = Answers(dto).Select(Clean).ToArray();
            if (!supplied.SequenceEqual(OriginalAnswers(entity)))
                return Conflict(new { message = "لا يمكن تعديل أو مسح الإجابات المحفوظة. استخدم إضافة إجابة." });
            if (dto.AnswerRevision != entity.AnswerRevision)
                return Conflict(new { message = "تم تحديث الطلب من نافذة أخرى. أعد فتح الطلب قبل الحفظ." });
            var author = await CurrentUsernameAsync();
            foreach (var addition in dto.AnswerAdditions ?? new())
                entity.AnswerHistory.Add(NewAnswer(addition.QuestionNumber, Clean(addition.Answer)!, author, entity.UpdatedAt.Value));
            entity.AnswerRevision++;

            var savedPhysicalFiles = new List<string>();
            try
            {
                await SaveFilesAsync(entity, files, savedPhysicalFiles);
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                foreach (var stored in savedPhysicalFiles) DeletePhysicalFile(stored);
                return Conflict(new { message = "تم تحديث أو غلق الطلب من نافذة أخرى. أعد فتحه قبل الحفظ." });
            }
            catch
            {
                foreach (var stored in savedPhysicalFiles)
                    DeletePhysicalFile(stored);
                throw;
            }

            return Ok(ToDetails(entity));
        }

        public sealed class AddNoteDto
        {
            public int? AnswerRevision { get; set; }
            public int QuestionNumber { get; set; }
            public string? Text { get; set; }
            public bool RequiresClarification { get; set; }
        }

        public sealed class ResolveNoteDto
        {
            public int? AnswerRevision { get; set; }
        }

        private Task<CustomerTechnicalSpecification?> LoadReviewAsync(int id) =>
            _db.CustomerTechnicalSpecifications
                .Include(x => x.Notes).Include(x => x.AnswerHistory)
                .Include(x => x.Attachments).Include(x => x.CreatedByUser)
                .FirstOrDefaultAsync(x => x.Id == id);

        // Class-level authorization requires the existing technical specifications permission.
        // All authorized viewers can comment; ownership is still required for answering.
        [HttpPost("{id:int}/notes")]
        public async Task<IActionResult> AddNote(int id, [FromBody] AddNoteDto dto)
        {
            if (CurrentUserId <= 0) return Unauthorized();
            var text = Clean(dto.Text);
            if (dto.QuestionNumber < 1 || dto.QuestionNumber > 15 || text == null || text.Length > 2000)
                return BadRequest(new { message = "اختر سؤالًا صحيحًا واكتب ملاحظة من 1 إلى 2000 حرف." });
            var entity = await LoadReviewAsync(id);
            if (entity == null) return NotFound(new { message = "الطلب غير موجود." });
            if (entity.IsFinalized) return Conflict(new { message = "الطلب مغلق نهائيًا ولا يمكن إضافة ملاحظات." });
            if (dto.AnswerRevision != entity.AnswerRevision)
                return Conflict(new { message = "تم تحديث الطلب. أعد فتح المعاينة وراجع أحدث البيانات قبل إضافة الملاحظة." });

            var now = DateTime.UtcNow;
            entity.Notes.Add(new CustomerTechnicalSpecificationNote
            {
                QuestionNumber = dto.QuestionNumber, Text = text,
                RequiresClarification = dto.RequiresClarification,
                CreatedByUserId = CurrentUserId, CreatedByUsername = await CurrentUsernameAsync(),
                CreatedAt = now,
                LastAnswerIdAtCreation = entity.AnswerHistory
                    .Where(a => a.QuestionNumber == dto.QuestionNumber).Select(a => a.Id).DefaultIfEmpty(0).Max()
            });
            entity.AnswerRevision++;
            entity.UpdatedAt = now;
            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "تم تحديث أو غلق الطلب بالتزامن. أعد فتح المعاينة قبل المحاولة مجددًا." });
            }
            return Ok(ToDetails(entity));
        }

        [HttpPost("{id:int}/notes/{noteId:int}/resolve")]
        public async Task<IActionResult> ResolveNote(int id, int noteId, [FromBody] ResolveNoteDto dto)
        {
            if (CurrentUserId <= 0) return Unauthorized();
            var entity = await LoadReviewAsync(id);
            if (entity == null) return NotFound(new { message = "الطلب غير موجود." });
            var note = entity.Notes.FirstOrDefault(n => n.Id == noteId);
            if (note == null) return NotFound(new { message = "الملاحظة غير موجودة." });
            if (note.CreatedByUserId != CurrentUserId)
                return StatusCode(403, new { message = "إغلاق طلب التوضيح مسموح لصاحب الملاحظة فقط." });
            if (entity.IsFinalized) return Conflict(new { message = "الطلب مغلق نهائيًا." });
            if (!note.RequiresClarification) return BadRequest(new { message = "هذه ملاحظة عامة وليست طلب توضيح." });
            if (note.ResolvedAt.HasValue) return Ok(ToDetails(entity));
            if (dto.AnswerRevision != entity.AnswerRevision)
                return Conflict(new { message = "تم تحديث الطلب. أعد فتح المعاينة لمراجعة أحدث الإجابات." });

            note.ResolvedAt = DateTime.UtcNow;
            note.ResolvedByUserId = CurrentUserId;
            note.ResolvedByUsername = await CurrentUsernameAsync();
            entity.AnswerRevision++;
            entity.UpdatedAt = note.ResolvedAt;
            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "تم تحديث الطلب أثناء المراجعة. أعد فتح المعاينة." });
            }
            return Ok(ToDetails(entity));
        }

        [HttpPost("{id:int}/finalize")]
        public async Task<IActionResult> Finalize(int id, [FromQuery] int? answerRevision)
        {
            var entity = await _db.CustomerTechnicalSpecifications.Include(x => x.Notes).FirstOrDefaultAsync(x => x.Id == id);

            if (entity == null)
                return NotFound(new { message = "المواصفات الفنية غير موجودة." });

            if (!IsOwner(entity))
                return StatusCode(403, new { message = "الغلق النهائي مسموح فقط لمنشئ الطلب." });

            if (entity.IsFinalized)
                return Ok(new { success = true, alreadyFinalized = true });

            if (string.IsNullOrWhiteSpace(entity.SignatureDataUrl))
                return BadRequest(new { message = "لا يمكن الغلق النهائي بدون توقيع العميل." });

            if (entity.Notes.Any(n => n.RequiresClarification && n.ResolvedAt == null))
                return Conflict(new { message = "لا يمكن الغلق النهائي قبل إغلاق طلبات التوضيح بواسطة أصحاب الملاحظات." });
            if (answerRevision != entity.AnswerRevision)
                return Conflict(new { message = "تم تحديث الطلب. أعد فتحه لمراجعة الإجابات قبل الغلق." });
            entity.AnswerRevision++;
            entity.IsFinalized = true;
            entity.FinalizedAt = DateTime.UtcNow;
            entity.FinalizedByUserId = CurrentUserId;
            entity.UpdatedAt = DateTime.UtcNow;

            try { await _db.SaveChangesAsync(); }
            catch (DbUpdateConcurrencyException)
            {
                return Conflict(new { message = "تم تحديث الطلب أثناء الغلق. راجع أحدث إجابات ثم أعد الغلق." });
            }

            return Ok(new
            {
                success = true,
                entity.Id,
                entity.RequestNumber,
                entity.IsFinalized,
                FinalizedAt = CorrectTimestamp(entity.FinalizedAt)
            });
        }

        // Intentionally NO DELETE endpoint for the whole request.
        // Business rule: records are not deleted from the application UI/API.

        [HttpDelete("{id:int}/attachments/{attachmentId:int}")]
        public async Task<IActionResult> DeleteAttachment(int id, int attachmentId)
        {
            var entity = await _db.CustomerTechnicalSpecifications
                .Include(x => x.Notes)
                .Include(x => x.AnswerHistory)
                .Include(x => x.CreatedByUser)
                .Include(x => x.Attachments)
                .FirstOrDefaultAsync(x => x.Id == id);

            if (entity == null)
                return NotFound(new { message = "المواصفات الفنية غير موجودة." });

            if (!IsOwner(entity))
                return StatusCode(403, new { message = "حذف المرفق مسموح فقط لمنشئ الطلب." });

            if (entity.IsFinalized)
                return Conflict(new { message = "تم الغلق النهائي لهذا الطلب ولا يمكن تعديل المرفقات." });

            var attachment = entity.Attachments.FirstOrDefault(x => x.Id == attachmentId);
            if (attachment == null)
                return NotFound(new { message = "المرفق غير موجود." });

            DeletePhysicalFile(attachment.StoredFileName);
            _db.CustomerTechnicalSpecificationAttachments.Remove(attachment);
            await _db.SaveChangesAsync();

            return Ok(new { success = true });
        }

        private object ToDetails(CustomerTechnicalSpecification x) => new
        {
            x.Id,
            x.RequestNumber,
            x.SalesOrderId,
            x.OrderNumber,
            x.SalesmanId,
            x.RepresentativeName,
            x.AnswerRevision,
            CanAddNote = CurrentUserId > 0 && !x.IsFinalized,
            Notes = x.Notes.OrderBy(n => n.Id).Select(n => new
            {
                n.Id, n.QuestionNumber, n.Text, n.CreatedByUserId, n.CreatedByUsername,
                CreatedAt = CorrectTimestamp(n.CreatedAt),
                n.RequiresClarification,
                Status = !n.RequiresClarification ? "note" : n.ResolvedAt.HasValue ? "resolved"
                    : x.AnswerHistory.Any(a => a.QuestionNumber == n.QuestionNumber && a.Id > n.LastAnswerIdAtCreation)
                        ? "awaiting_review" : "awaiting_reply",
                ResolvedAt = CorrectTimestamp(n.ResolvedAt),
                n.ResolvedByUsername,
                CanResolve = n.RequiresClarification && !n.ResolvedAt.HasValue && !x.IsFinalized
                    && CurrentUserId == n.CreatedByUserId
            }),
            AnswerHistory = x.AnswerHistory.OrderBy(a => a.Id).Select(a => new
            {
                a.Id, a.QuestionNumber, a.Answer, a.IsInitial,
                a.CreatedByUserId, a.CreatedByUsername,
                CreatedAt = CorrectTimestamp(a.CreatedAt)
            }),
            x.Answer01,
            x.Answer02,
            x.Answer03,
            x.Answer04,
            x.Answer05,
            x.Answer06,
            x.Answer07,
            x.Answer08,
            x.Answer09,
            x.Answer10,
            x.Answer11,
            x.Answer12,
            x.Answer13,
            x.Answer14,
            x.Answer15,
            x.SignatureDataUrl,
            x.IsFinalized,
            FinalizedAt = CorrectTimestamp(x.FinalizedAt),
            CreatedAt = CorrectTimestamp(x.CreatedAt),
            UpdatedAt = CorrectTimestamp(x.UpdatedAt),
            x.CreatedByUserId,
            CreatedByUsername = x.CreatedByUser?.Username,
            CanEdit = IsOwner(x) && !x.IsFinalized,
            Attachments = x.Attachments
                .OrderBy(a => a.Id)
                .Select(a => new
                {
                    a.Id,
                    a.OriginalFileName,
                    a.ContentType,
                    FileUrl = BuildAbsoluteFileUrl(a.FileUrl),
                    a.FileSize,
                    UploadedAt = CorrectTimestamp(a.UploadedAt)
                })
        };

        private string BuildAbsoluteFileUrl(string? fileUrl)
        {
            var value = (fileUrl ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            if (Uri.TryCreate(value, UriKind.Absolute, out var absolute)) return absolute.ToString();
            if (!value.StartsWith('/')) value = "/" + value;
            return $"{Request.Scheme}://{Request.Host}{value}";
        }

        private UpsertDto? Deserialize(string payload)
        {
            if (string.IsNullOrWhiteSpace(payload)) return null;
            try
            {
                return JsonSerializer.Deserialize<UpsertDto>(
                    payload,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch
            {
                return null;
            }
        }

        private async Task<(SalesOrder? Order, Salesman? Salesman, string? Error)> ValidateAndResolveAsync(UpsertDto dto)
        {
            if (dto.OrderNumber <= 0)
                return (null, null, "رقم أمر البيع مطلوب ويجب أن يكون رقمًا صحيحًا أكبر من صفر.");

            if (dto.SalesmanId <= 0)
                return (null, null, "يرجى اختيار المندوب من القائمة.");

            var order = await _db.SalesOrder
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.OrderNumber == dto.OrderNumber);

            if (order == null)
                return (null, null, "رقم أمر البيع غير موجود في النظام.");

            var salesman = await _db.Salesmen
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == dto.SalesmanId);

            if (salesman == null)
                return (null, null, "المندوب المحدد غير موجود.");

            foreach (var answer in Answers(dto))
            {
                if ((answer ?? string.Empty).Trim().Length > 500)
                    return (null, null, "كل إجابة يجب ألا تتجاوز 500 حرف.");
            }

            foreach (var addition in dto.AnswerAdditions ?? new())
            {
                if (addition == null || addition.QuestionNumber < 1 || addition.QuestionNumber > 15)
                    return (null, null, "رقم السؤال غير صحيح.");
                if (Clean(addition.Answer) is not string text || text.Length > 500)
                    return (null, null, "الإجابة الجديدة مطلوبة وبحد أقصى 500 حرف.");
            }
            return (order, salesman, null);
        }

        private static IEnumerable<string?> Answers(UpsertDto d) => new[]
        {
            d.Answer01, d.Answer02, d.Answer03, d.Answer04, d.Answer05,
            d.Answer06, d.Answer07, d.Answer08, d.Answer09, d.Answer10,
            d.Answer11, d.Answer12, d.Answer13, d.Answer14, d.Answer15
        };

        private async Task<string> CurrentUsernameAsync() =>
            await _db.Users.Where(u => u.Id == CurrentUserId).Select(u => u.Username).FirstOrDefaultAsync()
            ?? User.Identity?.Name ?? $"مستخدم #{CurrentUserId}";

        private CustomerTechnicalSpecificationAnswer NewAnswer(int question, string answer, string author, DateTime time, bool initial = false) => new()
        {
            QuestionNumber = question, Answer = answer, IsInitial = initial,
            CreatedByUserId = CurrentUserId, CreatedByUsername = author, CreatedAt = time
        };

        private static string?[] OriginalAnswers(CustomerTechnicalSpecification e) => new[]
        {
            e.Answer01, e.Answer02, e.Answer03, e.Answer04, e.Answer05,
            e.Answer06, e.Answer07, e.Answer08, e.Answer09, e.Answer10,
            e.Answer11, e.Answer12, e.Answer13, e.Answer14, e.Answer15
        }.Select(Clean).ToArray();

        private static string? Clean(string? value)
        {
            var v = (value ?? string.Empty).Trim();
            return string.IsNullOrWhiteSpace(v) ? null : v;
        }

        private static void ApplyAnswers(CustomerTechnicalSpecification e, UpsertDto d)
        {
            e.Answer01 = Clean(d.Answer01);
            e.Answer02 = Clean(d.Answer02);
            e.Answer03 = Clean(d.Answer03);
            e.Answer04 = Clean(d.Answer04);
            e.Answer05 = Clean(d.Answer05);
            e.Answer06 = Clean(d.Answer06);
            e.Answer07 = Clean(d.Answer07);
            e.Answer08 = Clean(d.Answer08);
            e.Answer09 = Clean(d.Answer09);
            e.Answer10 = Clean(d.Answer10);
            e.Answer11 = Clean(d.Answer11);
            e.Answer12 = Clean(d.Answer12);
            e.Answer13 = Clean(d.Answer13);
            e.Answer14 = Clean(d.Answer14);
            e.Answer15 = Clean(d.Answer15);
        }

        private static (string? Value, string? Error) ValidateSignature(string? dataUrl)
        {
            if (string.IsNullOrWhiteSpace(dataUrl))
                return (null, "التوقيع مطلوب ولا يمكن حفظ الطلب بدونه.");

            var value = dataUrl.Trim();
            var isSupported =
                value.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("data:image/jpeg;base64,", StringComparison.OrdinalIgnoreCase) ||
                value.StartsWith("data:image/jpg;base64,", StringComparison.OrdinalIgnoreCase);

            if (!isSupported)
                return (null, "صيغة التوقيع غير صحيحة.");

            if (value.Length > 1_000_000)
                return (null, "حجم التوقيع أكبر من المسموح.");

            var comma = value.IndexOf(',');
            if (comma < 0 || comma == value.Length - 1)
                return (null, "بيانات التوقيع غير صحيحة.");

            try
            {
                var bytes = Convert.FromBase64String(value[(comma + 1)..]);
                if (bytes.Length < 100)
                    return (null, "التوقيع غير مكتمل، يرجى التوقيع مرة أخرى.");
            }
            catch
            {
                return (null, "بيانات التوقيع غير صحيحة.");
            }

            return (value, null);
        }

        private string? ValidateFiles(List<IFormFile>? files)
        {
            if (files == null || files.Count == 0) return null;
            if (files.Count > 10) return "الحد الأقصى 10 مرفقات لكل عملية رفع.";

            foreach (var file in files)
            {
                if (file == null || file.Length == 0) continue;
                if (file.Length > 15 * 1024 * 1024)
                    return $"الملف {file.FileName} أكبر من 15MB.";

                var ext = Path.GetExtension(file.FileName);
                if (!AllowedExtensions.Contains(ext))
                    return $"امتداد الملف {ext} غير مسموح.";
            }

            return null;
        }

        private async Task SaveFilesAsync(
            CustomerTechnicalSpecification entity,
            List<IFormFile>? files,
            List<string> savedPhysicalFiles)
        {
            if (files == null || files.Count == 0) return;

            var root = _configuration["Uploads:RootPath"]
                ?? @"D:\MMusadFolder\AreekaFarahData\Uploads";

            var folder = Path.Combine(Path.GetFullPath(root), "TechnicalSpecifications");
            Directory.CreateDirectory(folder);

            foreach (var file in files)
            {
                if (file == null || file.Length == 0) continue;

                var ext = Path.GetExtension(file.FileName);
                var stored = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
                var full = Path.Combine(folder, stored);

                await using (var stream = new FileStream(
                    full,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None))
                {
                    await file.CopyToAsync(stream, HttpContext.RequestAborted);
                }

                savedPhysicalFiles.Add(stored);

                entity.Attachments.Add(new CustomerTechnicalSpecificationAttachment
                {
                    OriginalFileName = Path.GetFileName(file.FileName),
                    StoredFileName = stored,
                    ContentType = string.IsNullOrWhiteSpace(file.ContentType)
                        ? "application/octet-stream"
                        : file.ContentType,
                    FileSize = file.Length,
                    FileUrl = $"/Uploads/TechnicalSpecifications/{stored}",
                    UploadedAt = DateTime.UtcNow
                });
            }
        }

        private async Task<int> CalculateNextRequestNumberAsync()
        {
            var numbers = await _db.CustomerTechnicalSpecifications
                .AsNoTracking()
                .Where(x => x.RequestNumber.HasValue && x.RequestNumber.Value > 0)
                .Select(x => x.RequestNumber!.Value)
                .Distinct()
                .OrderBy(x => x)
                .ToListAsync();

            var expected = 1;
            foreach (var number in numbers)
            {
                if (number < expected) continue;
                if (number == expected)
                {
                    expected++;
                    continue;
                }

                // First gap found.
                break;
            }

            return expected;
        }

        // Makes the upgrade safe for already-existing rows after adding nullable RequestNumber.
        // Existing rows are numbered in Id order without requiring a manual backfill script.
        private async Task EnsureLegacyRequestNumbersAsync()
        {
            var legacyRows = await _db.CustomerTechnicalSpecifications
                .Where(x => !x.RequestNumber.HasValue || x.RequestNumber.Value <= 0)
                .OrderBy(x => x.Id)
                .ToListAsync();

            if (legacyRows.Count == 0) return;

            var used = (await _db.CustomerTechnicalSpecifications
                    .AsNoTracking()
                    .Where(x => x.RequestNumber.HasValue && x.RequestNumber.Value > 0)
                    .Select(x => x.RequestNumber!.Value)
                    .ToListAsync())
                .ToHashSet();

            var candidate = 1;
            foreach (var row in legacyRows)
            {
                while (used.Contains(candidate)) candidate++;
                row.RequestNumber = candidate;
                used.Add(candidate);
                candidate++;
            }

            await _db.SaveChangesAsync();
        }

        private static bool IsDuplicateRequestNumber(DbUpdateException exception)
        {
            var message = exception.InnerException?.Message ?? exception.Message;
            return message.Contains("RequestNumber", StringComparison.OrdinalIgnoreCase)
                || message.Contains("IX_CustomerTechnicalSpecifications_RequestNumber", StringComparison.OrdinalIgnoreCase);
        }

        private void DeletePhysicalFile(string storedFileName)
        {
            try
            {
                var root = _configuration["Uploads:RootPath"]
                    ?? @"D:\MMusadFolder\AreekaFarahData\Uploads";

                var full = Path.Combine(
                    Path.GetFullPath(root),
                    "TechnicalSpecifications",
                    Path.GetFileName(storedFileName));

                if (System.IO.File.Exists(full))
                    System.IO.File.Delete(full);
            }
            catch
            {
                // Physical cleanup failure must not crash the application request.
            }
        }
    }
}
