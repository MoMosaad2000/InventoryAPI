using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Models
{
    public class Supplier
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        // رقم الهاتف
        public string ContactInfo { get; set; } = string.Empty;

        // خانات موحدة مع العميل
        public string? Email { get; set; }
        public string? DeliveryLocation { get; set; }
        public string? Address { get; set; }

        // سيبناه موجود عشان الداتا القديمة/الفواتير القديمة متضربش
        public string TaxNumber { get; set; } = string.Empty;

        public ICollection<StockInVoucher>? StockInVouchers { get; set; }
    }
}
