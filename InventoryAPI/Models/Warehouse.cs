using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models
{
    public class Warehouse
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<WarehouseStock> Stocks { get; set; } = new List<WarehouseStock>();
    }

    public class WarehouseStock
    {
        public int Id { get; set; }

        public int WarehouseId { get; set; }
        public Warehouse Warehouse { get; set; } = null!;

        // Product = خامة، FinalProduct = منتج تام
        public string ItemType { get; set; } = "Product";

        public int? ProductId { get; set; }

        [ForeignKey("ProductId")]
        public Product? Product { get; set; }

        public int? FinalProductId { get; set; }

        [ForeignKey("FinalProductId")]
        public FinalProduct? FinalProduct { get; set; }

        // التعديل هنا: تحويل لـ decimal مع تحديد الحجم في الداتابيز
        [Column(TypeName = "decimal(65,30)")]
        public decimal Quantity { get; set; }
    }
}
