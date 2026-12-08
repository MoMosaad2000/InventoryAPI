using InventoryAPI.Models;
using System.ComponentModel.DataAnnotations.Schema;

public class StockTransfer
{
    public int Id { get; set; }
    public int FromWarehouseId { get; set; }
    public int ToWarehouseId { get; set; }
    public int? MaterialIssueId { get; set; }
    public string? WarehouseKeeperName { get; set; }
    public string? WarehouseKeeperSignature { get; set; }
    public DateTime TransferDate { get; set; } = DateTime.UtcNow;
    public string? OperatingOrder { get; set; }
    public string? Notes { get; set; }
    public List<StockTransferItem> Items { get; set; } = new();
}

public class StockTransferItem
{
    public int Id { get; set; }

    public int StockTransferId { get; set; }
    public StockTransfer? StockTransfer { get; set; }

    public int? StockInVoucherId { get; set; }

    // Product = خامة من جدول Products
    // FinalProduct = منتج تام من جدول FinalProducts
    public string ItemType { get; set; } = "Product"; // Product | FinalProduct

    public int? ProductId { get; set; }
    public Product? Product { get; set; }

    public int? FinalProductId { get; set; }
    public FinalProduct? FinalProduct { get; set; }

    // Snapshot عشان المعاينة تفضل شغالة حتى لو الاسم اتغير بعدين
    public string? ItemName { get; set; }
    public string? ItemCode { get; set; }

    public int WarehouseId { get; set; }
    public Warehouse? Warehouse { get; set; }

    public string Unit { get; set; } = "حبة";
    public decimal Quantity { get; set; } // بدل int
    public string? ColorCode { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Price { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    [Column(TypeName = "longtext")]
    public string? FifoAllocationsJson { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    [Column(TypeName = "decimal(18,2)")]
    public decimal? FifoTotalCost { get; set; }

    [NotMapped]
    public decimal TotalCost => FifoTotalCost ?? Quantity * Price;
}

// === DTO لصف التقرير ===
public class StockReportRow
{
    public DateTime TransferDate { get; set; }
    public string VoucherType { get; set; } = "";
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public string OperatingOrder { get; set; } = "";
    public decimal Quantity { get; set; } // بدل int
    public decimal UnitPrice { get; set; }
    public decimal TotalCost { get; set; }
    public int BalanceQty { get; set; }
    public decimal BalanceCost { get; set; }
}