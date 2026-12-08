// Models/ProductNameResolver.cs
using System.Collections.Generic;
using System.Linq;

namespace InventoryAPI.Models
{
    public static class ProductNameResolver
    {
        // ✅ اسم المنتج دايمًا للعرض فقط: بيترصد لايف من FinalProducts بالكود.
        // لو المنتج اتشال من الفاينل برودكت، بنرجع للاسم المحفوظ وقت الإدخال كـ fallback بس.
        public static Dictionary<string, string> BuildNameMap(IEnumerable<FinalProduct> finalProducts)
            => finalProducts
                .GroupBy(fp => fp.Code)
                .ToDictionary(g => g.Key, g => g.First().Name);

        public static string Resolve(Dictionary<string, string> nameByCode, string code, string fallbackName)
            => (!string.IsNullOrWhiteSpace(code) && nameByCode.TryGetValue(code, out var liveName) && !string.IsNullOrWhiteSpace(liveName))
                ? liveName
                : (fallbackName ?? "");
    }
}