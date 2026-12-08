using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace InventoryAPI.Models;

public sealed class SalesDailyReport
{
    public long Id { get; set; }
    public int SalesmanId { get; set; }
    public Salesman? Salesman { get; set; }
    public int CreatedByUserId { get; set; }
    public InventoryAPI.Models.Auth.User? CreatedByUser { get; set; }
    public DateOnly ReportDate { get; set; }
    public string RepresentativeName { get; set; } = "";
    public DateTime SavedAtUtc { get; set; }
    public string TasksJson { get; set; } = "[]";
    public int Calls { get; set; }
    public int Visits { get; set; }
    public int NewCustomers { get; set; }
    public int Quotations { get; set; }
    public int ConfirmedOrders { get; set; }
    public decimal Sales { get; set; }
    public string ContactsJson { get; set; } = "[]";
    public string Notes { get; set; } = "";
}

public sealed record SalesReportContact(string CustomerName, string ContactType, string? CustomerPhone, string Notes);

public sealed class CreateSalesReport
{
    [Required] public int? SalesmanId { get; set; }
    [Required] public DateOnly? ReportDate { get; set; }
    [Required] public int[]? Tasks { get; set; }
    [Required, Range(0, int.MaxValue)] public int? Calls { get; set; }
    [Required, Range(0, int.MaxValue)] public int? Visits { get; set; }
    [Required, Range(0, int.MaxValue)] public int? NewCustomers { get; set; }
    [Required, Range(0, int.MaxValue)] public int? Quotations { get; set; }
    [Required, Range(0, int.MaxValue)] public int? ConfirmedOrders { get; set; }
    [Required] public decimal? Sales { get; set; }
    [Required] public SalesReportContact[]? Contacts { get; set; }
    public string? Notes { get; set; }
}

public static class SalesReportRules
{
    public static readonly string[] Tasks = {
        "التواصل هاتفيًا مع العملاء الحاليين", "الاتصال بعملاء جدد وعرض المنتجات",
        "زيارة المعارض والعملاء المستهدفين", "متابعة العملاء الذين تمت زيارتهم سابقًا",
        "إرسال الكتالوجات وعروض الأسعار", "متابعة عروض الأسعار للحصول على الموافقة",
        "استلام طلبات الشراء وتأكيدها", "متابعة الطلبات ومواعيد التسليم",
        "تحديث بيانات العملاء ونتائج الزيارات", "تحديد مواعيد زيارات واتصالات اليوم التالي"
    };
    public static readonly string[] ContactTypes = { "زيارة معرض", "زيارة عميل", "اتصال هاتفي" };
    // Previous saved ContactsJson may contain Result instead of CustomerPhone; those records remain readable.
    private static TimeZoneInfo BusinessZone()
    {
        // Windows invariant globalization cannot translate IANA IDs to Windows IDs.
        try { return TimeZoneInfo.FindSystemTimeZoneById("Asia/Riyadh"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Arab Standard Time"); }
    }
    public static DateOnly Today(DateTimeOffset utcNow) => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(utcNow, BusinessZone()).DateTime);
    public static bool CanViewAll(int userId, string username, bool isMaster) => isMaster;
    public static bool Empty(SalesReportContact c) => string.IsNullOrWhiteSpace(c.CustomerName) &&
        string.IsNullOrWhiteSpace(c.ContactType) && string.IsNullOrWhiteSpace(c.CustomerPhone) && string.IsNullOrWhiteSpace(c.Notes);
    public static string? Validate(CreateSalesReport d, DateOnly today)
    {
        if (d.ReportDate != today) return "يسمح بحفظ تقرير اليوم فقط بتوقيت السعودية.";
        if (d.SalesmanId is null or <= 0) return "اختر اسم المندوب.";
        if (d.Tasks == null || d.Tasks.Any(x => x < 1 || x > 10) || d.Tasks.Distinct().Count() != d.Tasks.Length) return "توجد مهمة غير صحيحة.";
        if (new[] { d.Calls, d.Visits, d.NewCustomers, d.Quotations, d.ConfirmedOrders }.Any(x => x == null || x < 0 || x > 9999999)) return "أرقام النشاط مطلوبة وتقبل أعدادًا صحيحة غير سالبة.";
        if (d.Sales == null || d.Sales < 0 || d.Sales > 999999999.99m || decimal.Round(d.Sales.Value, 2) != d.Sales) return "المبيعات مبلغ غير سالب بمنزلتين عشريتين كحد أقصى.";
        if (d.Notes?.Length > 10000 || d.Contacts == null || d.Contacts.Any(c => c == null)) return "سجل التواصل غير صحيح.";
        if (d.Contacts.Where(c => !Empty(c)).Any(c => string.IsNullOrWhiteSpace(c.CustomerName) ||
            c.CustomerName.Length > 250 || !ContactTypes.Contains(c.ContactType) || !System.Text.RegularExpressions.Regex.IsMatch(c.CustomerPhone ?? "", @"^05[0-9]{8}$") || (c.Notes?.Length ?? 0) > 2000)) return "أكمل اسم العميل ونوع التواصل ورقم الجوال (10 أرقام يبدأ بـ 05) لكل صف مستخدم.";
        return null;
    }
    public static object View(SalesDailyReport r)
    {
        var tasks = JsonSerializer.Deserialize<int[]>(r.TasksJson) ?? Array.Empty<int>();
        return new { r.Id, r.SalesmanId, r.CreatedByUserId, r.ReportDate, r.RepresentativeName, r.SavedAtUtc,
            Tasks = tasks, Completion = tasks.Distinct().Count() * 10, r.Calls, r.Visits, r.NewCustomers,
            r.Quotations, r.ConfirmedOrders, r.Sales,
            Contacts = JsonSerializer.Deserialize<SalesReportContact[]>(r.ContactsJson), r.Notes };
    }
}
