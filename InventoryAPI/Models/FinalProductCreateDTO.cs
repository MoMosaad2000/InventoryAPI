// Models/FinalProductCreateDTO.cs
using Microsoft.AspNetCore.Http;

namespace InventoryAPI.Models
{
    public class FinalProductCreateDTO
    {
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";

        // قديم، بنسيبه للتوافق فقط
        public int MainCategoryId { get; set; } = 0;
        public int SubCategoryId { get; set; } = 0;

        // جديد: تصنيفات المنتج التام نصية يدوية
        public string MainCategoryName { get; set; } = "";
        public string SubCategoryName { get; set; } = "";

        public string Unit { get; set; } = "";
        public int WarehouseId { get; set; }

        public string? Description { get; set; }
        public double ProductionDurationHours { get; set; }

        // سعر البيع المبدئي، ويمكن تعديله لاحقاً من صفحات البيع وعروض الأسعار.
        public decimal InitialPrice { get; set; } = 0m;

        public string? ColorCode { get; set; }
        public IFormFile? ImageFile { get; set; }

        public string? Components { get; set; }
        public string? IndirectCosts { get; set; }
    }

    public class FinalProductComponentDTO
    {
        public int RawMaterialId { get; set; }
        public string Name { get; set; } = "";
        public string Code { get; set; } = "";
        public int UnitId { get; set; }
        public double Quantity { get; set; }
        public double Price { get; set; }
    }

    public class IndirectCostDTO
    {
        public string AccountCode { get; set; } = "";
        public string AccountName { get; set; } = "";
        public string AllocationBasis { get; set; } = "";
        public double UnitCost { get; set; }
        public string MainClassification { get; set; } = "";
    }
}