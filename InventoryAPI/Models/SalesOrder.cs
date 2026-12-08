// ✅ Models/SalesOrder.cs
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;


namespace InventoryAPI.Models
{
    public class SalesOrder
    {
        public int Id { get; set; }

        public DateTime CreationDate { get; set; } = DateTime.UtcNow;

        //  رقم أمر البيع (Sequence)
        public int OrderNumber { get; set; }

        //  ربط أمر البيع بعرض سعر (اختياري)
        [MaxLength(50)]
        public string? QuotationNumber { get; set; }

        public string RepresentativeName { get; set; } = string.Empty;

        // المصدر الحقيقي للمندوب/القسم من قاعدة البيانات، مع الاحتفاظ بالنصوص كـ snapshot.
        public int? SalesmanId { get; set; }
        public int? SalesDepartmentId { get; set; }

        //  تصنيف المبيعات للتقارير القادمة
        // SalesChannel: سوشيال ميديا / مبيعات مباشرة / مبيعات حكومية
        public string SalesChannel { get; set; } = string.Empty;

        // SalesDepartment: حسب القناة، ولو مبيعات حكومية يبقى null
        public string? SalesDepartment { get; set; }

        public DateTime ExpirationDate { get; set; }
        public string Notes { get; set; } = string.Empty;

        public string PaymentTerms { get; set; } = string.Empty;
        public string PaymentMethod { get; set; } = string.Empty;

        public decimal Subtotal { get; set; }
        public decimal TotalWithTax { get; set; }

        //  العميل: ممكن يكون من قاعدة بياناتنا أو مجرد Snapshot
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        // Snapshot fields (لو العميل اتكتب يدوي أو جاي من نظام خارجي)
        public string? CustomerName { get; set; }
        public string? CustomerExternalCode { get; set; }

        // ✅ Snapshot contact fields (عشان الفاتورة ما تطلعش فاضية)
        public string? CustomerMobile { get; set; }
        public string? CustomerAddress { get; set; }

        //  بيانات الإقرار القانوني في فاتورة أمر البيع / عرض السعر
        // يتم حفظها كصور Base64 ناتجة من التوقيع باللمس حتى لا يتم تعديلها كنص عادي.
        public string? LegalCustomerNameImage { get; set; }
        public string? LegalIdentityImage { get; set; }
        public string? LegalSignerRole { get; set; }
        public string? LegalMobileImage { get; set; }
        public string? LegalApprovalDateImage { get; set; }
        public string? LegalSignatureImage { get; set; }
        public string? LegalStampImage { get; set; }


        public List<SalesOrderItem> Items { get; set; } = new();
    }

    public class SalesOrderItem
    {
        public int Id { get; set; }
        public int SalesOrderId { get; set; }
        public SalesOrder? SalesOrder { get; set; }

        public string Notes { get; set; } = string.Empty;

        public string OrderName { get; set; } = string.Empty;
        public string OrderCode { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        // Percentage discount from 0 to 100.
        public decimal Discount { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }

        // احفظ الرسم/الصورة Base64 (اختياري)
        public string? Drawing { get; set; }
    }
}
