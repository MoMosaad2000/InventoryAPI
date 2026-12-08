// Models/StockOutVoucher.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    public class StockOutVoucher
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public DateTime TransferDate { get; set; } = DateTime.UtcNow;

        // Customer | Supplier
        public string DestinationType { get; set; } = "Customer";

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        // kept nullable for old records/backward compatibility only
        public int? ToWarehouseId { get; set; }
        public Warehouse? ToWarehouse { get; set; }

        public string? WarehouseKeeperName { get; set; }

        // ✅ خاصية حفظ التوقيع الإلكتروني كـ Base64
        public string? WarehouseKeeperSignature { get; set; }

        public string? OperatingOrder { get; set; }
        public string? Notes { get; set; }

        public List<StockOutVoucherItem> Items { get; set; } = new();
    }

    public class StockOutVoucherItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StockOutVoucherId { get; set; }
        public StockOutVoucher? StockOutVoucher { get; set; }

        [MaxLength(30)]
        public string ItemType { get; set; } = "Product";

        public int? ProductId { get; set; }
        public Product? Product { get; set; }

        public int? FinalProductId { get; set; }
        public FinalProduct? FinalProduct { get; set; }

        public string ProductCode { get; set; } = "";
        public string ProductName { get; set; } = "";
        public string Unit { get; set; } = "";

        [Required]
        public int WarehouseId { get; set; }
        public Warehouse? Warehouse { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        [Column(TypeName = "decimal(65,30)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Discount { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCost { get; set; }

        [System.Text.Json.Serialization.JsonIgnore]
        [Column(TypeName = "longtext")]
        public string? FifoAllocationsJson { get; set; }

        public string? ColorCode { get; set; } = "";
    }
}
