// Models/OperationCost.cs
using System;
using System.Collections.Generic;

namespace InventoryAPI.Models
{
    public class OperationCost
    {
        public int Id { get; set; }

        // ✅ الربط الحقيقي بقى بـ أمر الإنتاج نفسه، مش بالتوافق الرقمي مع أمر البيع
        public int OperationOrderId { get; set; }
        public OperationOrders OperationOrder { get; set; } = null!;

        // نسخة عرض مريحة (بتساوي OperationOrder.OrderNumber دايمًا)
        public int OrderNumber { get; set; }
        public DateTime OrderDate { get; set; }
        public string OrderStatus { get; set; }
        public ICollection<OperationCostItem> Items { get; set; }
    }

    public class OperationCostItem
    {
        public int Id { get; set; }
        public int OperationCostId { get; set; }
        public OperationCost OperationCost { get; set; }
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public decimal Quantity { get; set; }
        public decimal MaterialsCost { get; set; }
        public decimal WagesCost { get; set; }
        public decimal AdditionalOperatingCost { get; set; }
        public decimal TotalOperatingCost { get; set; }
        public decimal SalesMarketingCost { get; set; }
        public decimal AdminCost { get; set; }
        public decimal TotalProductCost { get; set; }
        public string Status { get; set; }
    }

    // DTO لتحديث حالة البنود أثناء التنفيذ (قبل الإغلاق فقط - مفيش أي تأثير على التقارير)
    public class UpdateOperationCostStatusDto
    {
        public string OrderStatus { get; set; }
        public List<UpdateCostItemStatusDto> Items { get; set; } = new();
    }

    public class UpdateCostItemStatusDto
    {
        public string ProductCode { get; set; }
        public string ProductName { get; set; }
        public string Status { get; set; }
    }
}