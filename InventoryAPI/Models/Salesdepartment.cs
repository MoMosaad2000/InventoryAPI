// ✅ Models/SalesDepartment.cs
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.Models
{
    // جدول واحد يمثل شجرة الأقسام (رئيسي + فرعي) عن طريق ParentId
    // لو ParentId = null            => الصف ده "قسم رئيسي" (زي: سوشيال ميديا)
    // لو ParentId = Id قسم رئيسي    => الصف ده "قسم فرعي" تابع له (زي: سناب شات تابع لسوشيال ميديا)
    public class SalesDepartment
    {
        public int Id { get; set; }

        // الرمز
        [MaxLength(50)]
        public string Code { get; set; } = string.Empty;

        // الوصف
        [MaxLength(250)]
        public string Description { get; set; } = string.Empty;

        // القسم الرئيسي (Foreign Key على نفس الجدول - null يعني هو نفسه رئيسي)
        public int? ParentId { get; set; }
        public SalesDepartment? Parent { get; set; }

        // الأقسام الفرعية التابعة لهذا القسم (لو هو رئيسي)
        public List<SalesDepartment> Children { get; set; } = new();

        // ✅ Many-to-Many: كل المناديب اللي شغالين في القسم/التفريعة دي
        public List<Salesman> Salesmen { get; set; } = new();
    }
}