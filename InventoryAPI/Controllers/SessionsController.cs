using InventoryAPI.Data;
using InventoryAPI.Models.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOrManager")]
public class SessionsController : ControllerBase
{
    private readonly InventoryDbContext _context;

    // The current MySQL session tables are returning DateTime values with
    // DateTimeKind.Unspecified while the clock value itself is Saudi local time.
    // We normalize those values back to UTC before sending them to the browser.
    private static readonly TimeZoneInfo RiyadhTimeZone = ResolveRiyadhTimeZone();

    public SessionsController(InventoryDbContext context)
    {
        _context = context;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

    [HttpGet]
    public async Task<IActionResult> GetSessions(
        [FromQuery] int? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        var query = _context.UserSessions
            .Include(session => session.User)
            .AsNoTracking()
            .AsQueryable();

        if (userId.HasValue)
            query = query.Where(session => session.UserId == userId.Value);

        // Query parameters without an offset are treated as Saudi local time.
        if (from.HasValue)
            query = query.Where(session => session.LoginAt >= ToDatabaseComparableTime(from.Value));

        if (to.HasValue)
            query = query.Where(session => session.LoginAt <= ToDatabaseComparableTime(to.Value));

        var rows = await query
            .OrderByDescending(session => session.LoginAt)
            .Take(500)
            .Select(session => new
            {
                session.Id,
                session.UserId,
                Username = session.User != null ? session.User.Username : string.Empty,
                session.IpAddress,
                session.Browser,
                session.OperatingSystem,
                session.Device,
                session.UserAgent,
                session.LoginAt,
                session.LastSeenAt,
                session.LogoutAt,
                session.IsActive
            })
            .ToListAsync();

        var data = rows.Select(session => new
        {
            session.Id,
            session.UserId,
            session.Username,
            session.IpAddress,
            Browser = ResolveBrowser(session.Browser, session.UserAgent),
            session.OperatingSystem,
            session.Device,
            LoginAt = ToUtcIsoFromDatabase(session.LoginAt),
            LastSeenAt = ToUtcIsoFromDatabase(session.LastSeenAt),
            LogoutAt = session.LogoutAt.HasValue ? ToUtcIsoFromDatabase(session.LogoutAt.Value) : null,
            session.IsActive
        });

        return Ok(new { success = true, data });
    }

    [HttpGet("activities")]
    public async Task<IActionResult> GetActivities(
        [FromQuery] int? userId,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    {
        var query = _context.UserActivities
            .Include(activity => activity.User)
            .AsNoTracking()
            .AsQueryable();

        if (userId.HasValue)
            query = query.Where(activity => activity.UserId == userId.Value);

        if (from.HasValue)
            query = query.Where(activity => activity.CreatedAt >= ToDatabaseComparableTime(from.Value));

        if (to.HasValue)
            query = query.Where(activity => activity.CreatedAt <= ToDatabaseComparableTime(to.Value));

        var rows = await query
            .OrderByDescending(activity => activity.CreatedAt)
            .Take(1000)
            .Select(activity => new
            {
                activity.Id,
                activity.UserId,
                Username = activity.User != null ? activity.User.Username : string.Empty,
                activity.Method,
                activity.Path,
                activity.StatusCode,
                activity.IpAddress,
                activity.UserAgent,
                activity.CreatedAt
            })
            .ToListAsync();

        var data = rows.Select(activity => new
        {
            activity.Id,
            activity.UserId,
            activity.Username,
            activity.Method,
            activity.Path,
            activity.StatusCode,
            activity.IpAddress,
            Browser = ResolveBrowser(null, activity.UserAgent),
            CreatedAt = ToUtcIsoFromDatabase(activity.CreatedAt)
        });

        return Ok(new { success = true, data });
    }

    [HttpPost("{id:int}/revoke")]
    public async Task<IActionResult> Revoke(int id)
    {
        var session = await _context.UserSessions.FirstOrDefaultAsync(item => item.Id == id);
        if (session == null)
            return NotFound(new { success = false, message = "Session not found" });

        var now = DateTime.UtcNow;
        session.IsActive = false;
        session.LogoutAt = now;
        session.LastSeenAt = now;

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = "SESSION_REVOKE",
            EntityName = "UserSession",
            EntityId = id
        });

        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }

    // The browser sends offset-aware values as UTC/offset values. Values without
    // an offset are interpreted as Saudi time because this page is Saudi-facing.
    private static DateTime ToDatabaseComparableTime(DateTime value)
    {
        if (value.Kind == DateTimeKind.Unspecified)
            return value;

        var utc = value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime();
        var riyadh = TimeZoneInfo.ConvertTimeFromUtc(utc, RiyadhTimeZone);
        return DateTime.SpecifyKind(riyadh, DateTimeKind.Unspecified);
    }

    // IMPORTANT:
    // MySQL/Pomelo commonly materializes DATETIME/TIMESTAMP values as
    // DateTimeKind.Unspecified. In this database the returned clock value is already
    // Saudi local time. The old code used SpecifyKind(value, Utc), which labelled
    // e.g. 14:51 Saudi as 14:51 UTC. The React page then converted it to Riyadh and
    // displayed 17:51 (+3 hours). We instead interpret Unspecified as Riyadh time and
    // convert it to true UTC before serialization.
    private static DateTime NormalizeDatabaseTimeToUtc(DateTime value)
    {
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => TimeZoneInfo.ConvertTimeToUtc(
                DateTime.SpecifyKind(value, DateTimeKind.Unspecified),
                RiyadhTimeZone)
        };
    }

    private static string ToUtcIsoFromDatabase(DateTime value)
    {
        return NormalizeDatabaseTimeToUtc(value)
            .ToString("O", CultureInfo.InvariantCulture);
    }

    private static TimeZoneInfo ResolveRiyadhTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Riyadh");
        }
        catch (TimeZoneNotFoundException)
        {
            // Windows fallback if the deployed server does not support IANA IDs.
            return TimeZoneInfo.FindSystemTimeZoneById("Arab Standard Time");
        }
    }

    private static string ResolveBrowser(string? storedBrowser, string? userAgent)
    {
        if (!string.IsNullOrWhiteSpace(storedBrowser) &&
            !storedBrowser.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return storedBrowser;
        }

        if (string.IsNullOrWhiteSpace(userAgent)) return "Unknown";
        if (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
        if (userAgent.Contains("OPR/", StringComparison.OrdinalIgnoreCase)) return "Opera";
        if (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)) return "Google Chrome";
        if (userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase)) return "Mozilla Firefox";
        if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase)) return "Safari";
        return "Other";
    }
}
