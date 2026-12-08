using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Models
{
    public class MaterialIssueCreateDto
    {
        public int? OperatingOrderNumber { get; set; }

        public int FromWarehouseId { get; set; }

        public int? ToWarehouseId { get; set; }

        public string? DestinationType { get; set; } = "Warehouse";
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }

        public int? DepartmentCategoryId { get; set; }

        [MaxLength(150)]
        public string? RequesterName { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public string? RequesterSignatureBase64 { get; set; }
        public string? StoreKeeperSignatureBase64 { get; set; }

        [Required]
        public List<MaterialIssueLineCreateDto> Lines { get; set; } = new();
    }

    public class MaterialIssueLineCreateDto
    {
        public string? ItemType { get; set; } = "Product";

        public int? ProductId { get; set; }
        public int? FinalProductId { get; set; }

        public string? ProductCode { get; set; }
        public string? ProductName { get; set; }
        public string? Unit { get; set; }
        public string? ColorCode { get; set; }
        public decimal RequestedQty { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }
    }
}