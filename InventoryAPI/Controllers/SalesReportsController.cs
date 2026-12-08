using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using InventoryAPI.Data;
using InventoryAPI.Models;
using InventoryAPI.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySqlConnector;

namespace InventoryAPI.Controllers;

[ApiController, Authorize, Route("api/SalesReports")]
public sealed class SalesReportsController(InventoryDbContext db) : ControllerBase
{
    private async Task<User?> Actor() =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
            ? await db.Users.Include(u => u.Role).ThenInclude(r => r!.RolePermissions)
                .ThenInclude(rp => rp.Permission).AsNoTracking()
                .SingleOrDefaultAsync(u => u.Id == id && u.IsActive && !u.IsDeleted) : null;

    // These are account IDs (Users.Id), never Salesmen.Id.
    private static readonly int[] ManagerIds = { 11, 13, 23, 24 }; // admin, Hazem, owner, Sami
    private static readonly Dictionary<int, int> KnownSalesmen = new()
    {
        [25] = 35, // Ehab
        [26] = 36, // Osama
        [31] = 37, // Abdullah
        [32] = 39  // Mahmoud
    };
    // Do not use generic role permissions such as '*' or sales:manage here:
    // accountant may inherit them and must never access sales reports.
    // Only the two explicit sales-reports permissions count (assigned from the users page).
    private static bool Has(User u, string permission) =>
        u.Role?.RolePermissions.Any(rp => rp.Permission != null && rp.Permission.Name == permission) == true;
    // Can read every report.
    private static bool Manager(User u) => ManagerIds.Contains(u.Id) || Has(u, "sales-reports:view-all");
    // Can create a report on behalf of any salesman.
    private static bool OnBehalf(User u) => ManagerIds.Contains(u.Id) ||
        (Has(u, "sales-reports:create") && Has(u, "sales-reports:view-all"));
    private static bool KnownRepresentative(User u) => KnownSalesmen.ContainsKey(u.Id);
    private static string SaudiMobile(string? raw)
    {
        var digits = new string((raw ?? "").Where(char.IsDigit).ToArray());
        if (digits.StartsWith("00966")) digits = digits[5..];
        else if (digits.StartsWith("966")) digits = digits[3..];
        if (digits.Length == 9 && digits.StartsWith("5")) digits = "0" + digits;
        return digits.Length == 10 && digits.StartsWith("05") ? digits : "";
    }
    private async Task<int?> ResolveSalesmanId(User u)
    {
        if (KnownSalesmen.TryGetValue(u.Id, out var knownId))
            return await db.Salesmen.AsNoTracking().AnyAsync(s => s.Id == knownId) ? knownId : null;
        var mobile = SaudiMobile(u.PhoneNumber);
        if (mobile.Length == 0) return null;
        var users = await db.Users.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted)
            .Select(x => new { x.Id, x.PhoneNumber }).ToListAsync();
        // Refuse ambiguous identity matches, including duplicate user phone numbers.
        if (users.Count(x => SaudiMobile(x.PhoneNumber) == mobile) != 1) return null;
        var salesmen = await db.Salesmen.AsNoTracking()
            .Select(s => new { s.Id, s.MobileNumber }).ToListAsync();
        var matches = salesmen.Where(s => SaudiMobile(s.MobileNumber) == mobile).ToList();
        return matches.Count == 1 ? matches[0].Id : null;
    }
    private static bool AdminTest(User u) => OnBehalf(u);
    private IQueryable<SalesDailyReport> Scope(User u) => db.SalesDailyReports.AsNoTracking()
        .Where(r => Manager(u) || r.CreatedByUserId == u.Id);

    private static IQueryable<SalesDailyReport> Filter(IQueryable<SalesDailyReport> q, string? day, string? month, int? salesmanId)
    {
        if (!string.IsNullOrEmpty(day) && !string.IsNullOrEmpty(month)) throw new ArgumentException("اختر يومًا أو شهرًا فقط.");
        if (!string.IsNullOrEmpty(day))
        {
            if (!DateOnly.TryParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) throw new ArgumentException("تاريخ غير صحيح.");
            q = q.Where(r => r.ReportDate == d);
        }
        if (!string.IsNullOrEmpty(month))
        {
            if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) || start.Year == 9999 && start.Month == 12) throw new ArgumentException("شهر غير صحيح.");
            q = q.Where(r => r.ReportDate >= start && r.ReportDate < start.AddMonths(1));
        }
        if (salesmanId.HasValue) q = q.Where(r => r.SalesmanId == salesmanId.Value);
        return q.OrderByDescending(r => r.ReportDate).ThenByDescending(r => r.Id);
    }
    [HttpGet("context")]
    public async Task<IActionResult> Context()
    {
        var u = await Actor(); if (u == null) return Unauthorized();
        if (!Manager(u) && await ResolveSalesmanId(u) is null) return Forbid();
        var all = Manager(u);
        var test = OnBehalf(u);
        var mapped = await ResolveSalesmanId(u);
        var salesmen = test ? await db.Salesmen.AsNoTracking().OrderBy(s => s.Name).Select(s => new { s.Id, s.Name }).ToListAsync()
            : await db.Salesmen.AsNoTracking().Where(s => s.Id == mapped).Select(s => new { s.Id, s.Name }).ToListAsync();
        var today = SalesReportRules.Today(DateTimeOffset.UtcNow);
        var submitted = await db.SalesDailyReports.AnyAsync(r => r.CreatedByUserId == u.Id && r.ReportDate == today);
        return Ok(new { today, canViewAll = all, canCreate = (test || mapped is > 0) && !submitted, adminTest = test, alreadySubmitted = submitted, mappingRequired = !all && mapped is not > 0,
            salesmanId = mapped, salesmen, tasks = SalesReportRules.Tasks, contactTypes = SalesReportRules.ContactTypes });
    }
    [HttpGet]
    public async Task<IActionResult> List(string? day, string? month, int? salesmanId)
    {
        var u = await Actor(); if (u == null) return Unauthorized(); if (!Manager(u) && await ResolveSalesmanId(u) is null) return Forbid();
        try { return Ok((await Filter(Scope(u), day, month, salesmanId).ToListAsync()).Select(SalesReportRules.View)); }
        catch (ArgumentException e) { return BadRequest(new { message = e.Message }); }
    }
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Detail(long id)
    {
        var u = await Actor(); if (u == null) return Unauthorized(); if (!Manager(u) && await ResolveSalesmanId(u) is null) return Forbid();
        var r = await Scope(u).SingleOrDefaultAsync(r => r.Id == id);
        return r == null ? NotFound() : Ok(SalesReportRules.View(r));
    }
    [HttpPost]
    public async Task<IActionResult> Save([FromBody] CreateSalesReport dto)
    {
        var u = await Actor(); if (u == null) return Unauthorized();
        var today = SalesReportRules.Today(DateTimeOffset.UtcNow);
        var error = SalesReportRules.Validate(dto, today);
        if (error != null) return BadRequest(new { message = error });
        var isManager = OnBehalf(u);
        var mappedId = isManager ? dto.SalesmanId : await ResolveSalesmanId(u);
        if (mappedId is not > 0)
            return BadRequest(new { message = "حساب المندوب غير مربوط بسجل Salesmen. تأكد من تطابق رقم الجوال بين Users وSalesmen وعدم تكراره." });
        var mapped = mappedId.Value;
        if (!isManager && dto.SalesmanId != mapped)
            return BadRequest(new { message = "لا يمكنك تسجيل تقرير باسم مندوب آخر." });
        var salesman = await db.Salesmen.AsNoTracking().SingleOrDefaultAsync(s => s.Id == mapped);
        if (salesman == null) return BadRequest(new { message = "ربط حساب المندوب غير صحيح." });
        var r = new SalesDailyReport { SalesmanId = mapped, RepresentativeName = salesman.Name, CreatedByUserId = u.Id,
            ReportDate = today, SavedAtUtc = DateTime.UtcNow,
            TasksJson = JsonSerializer.Serialize(dto.Tasks!.Order()), Calls = dto.Calls!.Value, Visits = dto.Visits!.Value,
            NewCustomers = dto.NewCustomers!.Value, Quotations = dto.Quotations!.Value, ConfirmedOrders = dto.ConfirmedOrders!.Value,
            Sales = dto.Sales!.Value, Notes = dto.Notes ?? "",
            ContactsJson = JsonSerializer.Serialize(dto.Contacts!.Where(c => !SalesReportRules.Empty(c))
                .Select(c => c with { CustomerName = c.CustomerName.Trim(), CustomerPhone = c.CustomerPhone?.Trim(), Notes = c.Notes ?? "" })) };
        db.SalesDailyReports.Add(r);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException e) when (e.InnerException is MySqlException { Number: 1062 })
        { return Conflict(new { message = "تم حفظ تقرير هذا الحساب اليوم بالفعل." }); }
        return Created($"/api/SalesReports/{r.Id}", SalesReportRules.View(r));
    }
    [HttpPut("{id:long}"), HttpPatch("{id:long}"), HttpDelete("{id:long}")]
    public IActionResult Immutable(long id) => StatusCode(405, new { message = "التقرير محفوظ ولا يمكن تعديله أو حذفه." });
}
