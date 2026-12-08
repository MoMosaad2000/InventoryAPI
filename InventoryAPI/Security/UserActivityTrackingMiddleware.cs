using InventoryAPI.Data;
using InventoryAPI.Models.Auth;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace InventoryAPI.Security;

public class UserActivityTrackingMiddleware
{
    private readonly RequestDelegate _next;

    // Avoid writing LastSeenAt to the database on every API request.
    private static readonly TimeSpan LastSeenWriteInterval = TimeSpan.FromMinutes(2);

    public UserActivityTrackingMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task Invoke(HttpContext context, InventoryDbContext db)
    {
        await _next(context);

        if (!context.User.Identity?.IsAuthenticated ?? true)
            return;

        if (!context.Request.Path.StartsWithSegments("/api"))
            return;

        if (!int.TryParse(
                context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                out var userId))
            return;

        var now = DateTime.UtcNow;
        var sid = context.User.FindFirst("sid")?.Value;
        int? userSessionId = null;

        // Update the current session only when enough time has passed. This keeps
        // LastSeenAt useful without creating a database UPDATE for every request.
        if (!string.IsNullOrWhiteSpace(sid))
        {
            var session = await db.UserSessions
                .FirstOrDefaultAsync(s => s.SessionKey == sid && s.UserId == userId && s.IsActive);

            if (session != null)
            {
                userSessionId = session.Id;

                var lastSeenUtc = session.LastSeenAt.Kind switch
                {
                    DateTimeKind.Utc => session.LastSeenAt,
                    DateTimeKind.Local => session.LastSeenAt.ToUniversalTime(),
                    _ => DateTime.SpecifyKind(session.LastSeenAt, DateTimeKind.Utc)
                };

                if (now - lastSeenUtc >= LastSeenWriteInterval)
                    session.LastSeenAt = now;
            }
        }

        db.UserActivities.Add(new UserActivity
        {
            UserId = userId,
            UserSessionId = userSessionId,
            Method = context.Request.Method,
            Path = context.Request.Path.Value ?? string.Empty,
            StatusCode = context.Response.StatusCode,
            IpAddress = GetIp(context),
            UserAgent = context.Request.Headers.UserAgent.ToString(),
            CreatedAt = now
        });

        await db.SaveChangesAsync();
    }

    private static string? GetIp(HttpContext context)
    {
        return context.Request.Headers["X-Forwarded-For"]
                   .FirstOrDefault()?
                   .Split(',')[0]
                   .Trim()
               ?? context.Connection.RemoteIpAddress?.ToString();
    }
}
