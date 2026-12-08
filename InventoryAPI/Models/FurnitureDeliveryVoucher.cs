// Models/FurnitureDeliveryVoucher.cs
using System;
using System.Collections.Generic;

namespace InventoryAPI.Models
{
    public class FurnitureDeliveryVoucher
    {
        public int Id { get; set; }

        // رقم سند تسليم الأثاث الداخلي
        public string VoucherNumber { get; set; } = string.Empty;

        // ربط اختياري برقم أمر البيع
        public int? SalesOrderId { get; set; }
        public int? SalesOrderNumber { get; set; }

        public DateTime VoucherDate { get; set; } = DateTime.UtcNow;

        // بيانات العميل Snapshot من Basma
        public string CustomerCode { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerMobile { get; set; } = string.Empty;
        public string CustomerAddress { get; set; } = string.Empty;

        // إقرار الاستلام
        public string ReceiverName { get; set; } = string.Empty;
        public DateTime? ReceiverDate { get; set; }

        // بيانات الإقرار القانوني المكتوبة باللمس على التابلت Base64 image
        public string? ReceiverFullNameDrawing { get; set; }
        public string? ReceiverIdentityDrawing { get; set; }
        public string ReceiverRole { get; set; } = string.Empty;
        public string? ReceiverDeliveryDateTimeDrawing { get; set; }
        public string? ReceiverMobileDrawing { get; set; }

        // توقيع المستلم Base64 image
        public string? ReceiverSignature { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public List<FurnitureDeliveryVoucherItem> Items { get; set; } = new();
    }

    public class FurnitureDeliveryVoucherItem
    {
        public int Id { get; set; }

        public int FurnitureDeliveryVoucherId { get; set; }
        public FurnitureDeliveryVoucher? FurnitureDeliveryVoucher { get; set; }

        public int Serial { get; set; }

        // Snapshot من FinalProduct
        public int? FinalProductId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;

        public decimal Quantity { get; set; }

        // السعر اختياري للتقارير، لا يظهر في سند الطباعة الأساسي
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }

        // ملاحظات مكتوبة أو مرسومة بالقلم على التابلت / الماوس Base64 image
        public string Notes { get; set; } = string.Empty;
        public string? NotesDrawing { get; set; }
    }
}
