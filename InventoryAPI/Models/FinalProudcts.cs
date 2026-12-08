// Models/FinalProudcts.cs
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations.Schema;
using System;
using System.Linq;

namespace InventoryAPI.Models
{
    public class FinalProduct
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";

        // احتفظنا بالـ Ids القديمة عشان ما نكسرش أي كود قديم/تقارير قديمة.
        // الجديد للاستخدام في تصنيفات المنتج التام هو الأسماء النصية التالية.
        public int MainCategoryId { get; set; } = 0;
        public int SubCategoryId { get; set; } = 0;
        public string MainCategoryName { get; set; } = "";
        public string SubCategoryName { get; set; } = "";

        public string Unit { get; set; } = "";
        public int WarehouseId { get; set; }
        public string Description { get; set; } = "";
        public string? ImagePath { get; set; }
        public double ProductionDurationHours { get; set; }

        // سعر بيع مبدئي للمنتج. القيمة الافتراضية صفر للحفاظ على المنتجات القديمة.
        [Column(TypeName = "decimal(18,2)")]
        public decimal InitialPrice { get; set; } = 0m;

        public string? ColorCode { get; set; }
        public List<FinalProductComponent> Components { get; set; } = new();
        public List<IndirectCost> IndirectCosts { get; set; } = new();

        [NotMapped]
        public double DirectMaterialsCost => Components?.Sum(c => c.Quantity * c.Price) ?? 0;

        [NotMapped]
        public double TotalIndirectCost => IndirectCosts?.Sum(c => c.UnitCost) ?? 0;

        // إجمالي التكلفة الصناعية = الخامات المباشرة + الرواتب/الأجور الإنتاجية + المصاريف التشغيلية الإضافية فقط
        // يتم استبعاد التكاليف العمومية والإدارية وتكاليف البيع والتسويق.
        [NotMapped]
        public double TotalIndustrialCost
        {
            get
            {
                var direct = DirectMaterialsCost;
                var industrialIndirect = IndirectCosts?
                    .Where(c => IsIndustrialClassification(c.MainClassification) || IsIndustrialClassification(c.AccountName))
                    .Sum(c => c.UnitCost) ?? 0;

                return Math.Round(direct + industrialIndirect, 2);
            }
        }

        private static bool IsIndustrialClassification(string? value)
        {
            var v = (value ?? "").Trim();
            return v == "تكلفة الرواتب والأجور الأنتاجية"
                   || v == "تكلفة الرواتب والأجور الإنتاجية"
                   || v == "المصاريف التشغيلية الإضافية";
        }
    }

    public class FinalProductComponent
    {
        public int Id { get; set; }
        public int? FinalProductId { get; set; }

        public int RawMaterialId { get; set; }
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";
        public int UnitId { get; set; }
        public double Quantity { get; set; }
        public double Price { get; set; }
        public double UnitCost => Quantity * Price;

        public FinalProduct? FinalProduct { get; set; }
    }

    public class IndirectCost
    {
        public int Id { get; set; }
        public int FinalProductId { get; set; }

        public string AccountCode { get; set; } = "";
        public string AccountName { get; set; } = "";
        public string AllocationBasis { get; set; } = "";
        public double UnitCost { get; set; }
        public string MainClassification { get; set; } = "";

        public FinalProduct? FinalProduct { get; set; }
    }
}