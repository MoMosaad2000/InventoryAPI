using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    public class StockInVoucher
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int SequenceNumber { get; set; }

        [Required]
        public DateTime TransferDate { get; set; } = DateTime.UtcNow;

        [MaxLength(30)]
        public string SourceType { get; set; } = "Supplier";

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public string? WarehouseKeeperName { get; set; }
        public string? WarehouseKeeperSignature { get; set; }

        public string? OperatingOrder { get; set; }
        public string? Notes { get; set; }

        public List<StockInVoucherItem> Items { get; set; } = new();
    }

    public class StockInVoucherItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StockInVoucherId { get; set; }
        public StockInVoucher? StockInVoucher { get; set; }

        [MaxLength(30)]
        public string ItemType { get; set; } = "Product";

        public int? ProductId { get; set; }
        public Product? Product { get; set; }

        public int? FinalProductId { get; set; }
        public FinalProduct? FinalProduct { get; set; }

        public string? ItemName { get; set; }
        public string? ItemCode { get; set; }

        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        [Required]
        public int WarehouseId { get; set; }
        public Warehouse? Warehouse { get; set; }

        [Required]
        public decimal Quantity { get; set; } // بدل int

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Discount { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalCost { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,6)")]
        public decimal RemainingQuantity { get; set; }

        public string? Unit { get; set; } = "حبة";
        public string? ColorCode { get; set; } = "";
    }
}