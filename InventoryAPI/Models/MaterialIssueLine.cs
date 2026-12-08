using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    public class MaterialIssueLine
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public int MaterialIssueId { get; set; }
        public MaterialIssue MaterialIssue { get; set; } = null!;

        public int LineNo { get; set; }

        public int? ProductId { get; set; }
        public int? FinalProductId { get; set; }

        [MaxLength(30)]
        public string ItemType { get; set; } = "Product";

        [MaxLength(100)]
        public string ProductCode { get; set; } = "";

        [MaxLength(250)]
        public string ProductName { get; set; } = "";

        [MaxLength(50)]
        public string Unit { get; set; } = "";

        [MaxLength(50)]
        public string ColorCode { get; set; } = "";

        [Column(TypeName = "decimal(18,3)")]
        public decimal RequestedQty { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal AvailableQtyAtTime { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal UnitPrice { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal TotalCost { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}