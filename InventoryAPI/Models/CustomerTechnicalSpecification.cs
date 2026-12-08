using InventoryAPI.Models.Auth;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace InventoryAPI.Models
{
    public class CustomerTechnicalSpecification
    {
        public int Id { get; set; }
        public List<CustomerTechnicalSpecificationNote> Notes { get; set; } = new();
        public int AnswerRevision { get; set; }
        public List<CustomerTechnicalSpecificationAnswer> AnswerHistory { get; set; } = new();

        // رقم الطلب الداخلي للمواصفات الفنية.
        // Nullable فقط لدعم السجلات القديمة أثناء أول Migration؛
        // الكنترولر يقوم بترقيم أي سجل قديم تلقائياً، وكل سجل جديد يأخذ رقماً حقيقياً.
        public int? RequestNumber { get; set; }

        public int SalesOrderId { get; set; }
        [JsonIgnore]
        public SalesOrder? SalesOrder { get; set; }

        // رقم أمر البيع الفعلي القادم من SalesOrder.OrderNumber.
        public int OrderNumber { get; set; }

        public int SalesmanId { get; set; }
        [JsonIgnore]
        public Salesman? Salesman { get; set; }

        [MaxLength(150)]
        public string RepresentativeName { get; set; } = string.Empty;

        [MaxLength(500)] public string? Answer01 { get; set; }
        [MaxLength(500)] public string? Answer02 { get; set; }
        [MaxLength(500)] public string? Answer03 { get; set; }
        [MaxLength(500)] public string? Answer04 { get; set; }
        [MaxLength(500)] public string? Answer05 { get; set; }
        [MaxLength(500)] public string? Answer06 { get; set; }
        [MaxLength(500)] public string? Answer07 { get; set; }
        [MaxLength(500)] public string? Answer08 { get; set; }
        [MaxLength(500)] public string? Answer09 { get; set; }
        [MaxLength(500)] public string? Answer10 { get; set; }
        [MaxLength(500)] public string? Answer11 { get; set; }
        [MaxLength(500)] public string? Answer12 { get; set; }
        [MaxLength(500)] public string? Answer13 { get; set; }
        [MaxLength(500)] public string? Answer14 { get; set; }
        [MaxLength(500)] public string? Answer15 { get; set; }

        // Required by business rule. Kept as longtext in DbContext because it is a PNG/JPEG data URL.
        [Required]
        public string SignatureDataUrl { get; set; } = string.Empty;

        public bool IsFinalized { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public int? FinalizedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public int CreatedByUserId { get; set; }
        [JsonIgnore]
        public User? CreatedByUser { get; set; }

        public List<CustomerTechnicalSpecificationAttachment> Attachments { get; set; } = new();
    }

    // Append-only through the API. User/name/time are supplied by the server.
    public class CustomerTechnicalSpecificationAnswer
    {
        public int Id { get; set; }
        public int CustomerTechnicalSpecificationId { get; set; }
        [JsonIgnore] public CustomerTechnicalSpecification? CustomerTechnicalSpecification { get; set; }
        public int QuestionNumber { get; set; }
        [MaxLength(500)] public string Answer { get; set; } = string.Empty;
        public bool IsInitial { get; set; }
        public int CreatedByUserId { get; set; }
        [MaxLength(256)] public string CreatedByUsername { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class CustomerTechnicalSpecificationNote
    {
        public int Id { get; set; }
        public int CustomerTechnicalSpecificationId { get; set; }
        [JsonIgnore] public CustomerTechnicalSpecification? CustomerTechnicalSpecification { get; set; }
        public int QuestionNumber { get; set; }
        [MaxLength(2000)] public string Text { get; set; } = string.Empty;
        public int CreatedByUserId { get; set; }
        [MaxLength(256)] public string CreatedByUsername { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool RequiresClarification { get; set; }
        // Last answer visible when this note was created; later answers are replies.
        public int LastAnswerIdAtCreation { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public int? ResolvedByUserId { get; set; }
        [MaxLength(256)] public string? ResolvedByUsername { get; set; }
    }

    public class CustomerTechnicalSpecificationAttachment
    {
        public int Id { get; set; }
        public int CustomerTechnicalSpecificationId { get; set; }
        [JsonIgnore]
        public CustomerTechnicalSpecification? CustomerTechnicalSpecification { get; set; }

        [MaxLength(255)] public string OriginalFileName { get; set; } = string.Empty;
        [MaxLength(255)] public string StoredFileName { get; set; } = string.Empty;
        [MaxLength(150)] public string ContentType { get; set; } = string.Empty;
        [MaxLength(1000)] public string FileUrl { get; set; } = string.Empty;
        public long FileSize { get; set; }
        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
