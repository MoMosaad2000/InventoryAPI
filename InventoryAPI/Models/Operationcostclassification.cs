// Models/OperationCostClassification.cs
namespace InventoryAPI.Models
{
    public static class OperationCostClassification
    {
        private static string Normalize(string? s) => (s ?? "").Trim().ToLowerInvariant();

        public static bool IsWages(string? cls)
        {
            var s = Normalize(cls);
            return s.Contains("رواتب") || s.Contains("أجور") || s.Contains("اجور");
        }

        public static bool IsExtraOperating(string? cls)
        {
            var s = Normalize(cls);
            return s.Contains("تشغيل") || s.Contains("تشغيلية") || s.Contains("تشغيليه");
        }

        public static bool IsSalesMarketing(string? cls)
        {
            var s = Normalize(cls);
            return s.Contains("بيع") || s.Contains("تسويق") || s.Contains("الدعاية") || s.Contains("اعلان") || s.Contains("إعلان");
        }

        public static bool IsAdmin(string? cls)
        {
            var s = Normalize(cls);
            return s.Contains("عمومية") || s.Contains("ادارية") || s.Contains("إدارية") || s.Contains("إداري");
        }
    }
}