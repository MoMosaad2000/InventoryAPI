// Security/AuditLoggingMiddleware.cs
using InventoryAPI.Data;
using InventoryAPI.Models.Auth;
using System.Text.Json;

namespace InventoryAPI.Security
{
    public class AuditLoggingMiddleware
    {
        private readonly RequestDelegate _next;

        public AuditLoggingMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context, InventoryDbContext dbContext)
        {
            // تجاهل طلبات المصادقة
            if (context.Request.Path.StartsWithSegments("/api/auth"))
            {
                await _next(context);
                return;
            }

            var startTime = DateTime.UtcNow;
            var originalBody = context.Response.Body;

            using var memStream = new MemoryStream();
            context.Response.Body = memStream;

            try
            {
                await _next(context);

                // تسجيل الـ Audit Log بعد التنفيذ
                if (context.User.Identity?.IsAuthenticated == true)
                {
                    var userIdClaim = context.User.FindFirst("sub") ?? 
                                     context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier);
                    
                    if (userIdClaim != null && int.TryParse(userIdClaim.Value, out int userId))
                    {
                        var action = GetActionFromMethod(context.Request.Method);
                        var entityName = GetEntityNameFromPath(context.Request.Path);

                        if (!string.IsNullOrEmpty(entityName) && action != "Read")
                        {
                            var auditLog = new AuditLog
                            {
                                UserId = userId,
                                Action = action,
                                EntityName = entityName,
                                Timestamp = startTime,
                                IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                                UserAgent = context.Request.Headers["User-Agent"].ToString()
                            };

                            dbContext.AuditLogs.Add(auditLog);
                            await dbContext.SaveChangesAsync();
                        }
                    }
                }
            }
            finally
            {
                context.Response.Body = originalBody;
            }
        }

        private string GetActionFromMethod(string method)
        {
            return method.ToUpperInvariant() switch
            {
                "POST" => "Create",
                "PUT" or "PATCH" => "Update",
                "DELETE" => "Delete",
                "GET" => "Read",
                _ => "Unknown"
            };
        }

        private string GetEntityNameFromPath(PathString path)
        {
            var pathSegments = path.Value?.Split('/') ?? Array.Empty<string>();
            
            // استخراج اسم الـ Controller من المسار
            foreach (var segment in pathSegments)
            {
                if (segment.EndsWith("Controller", StringComparison.OrdinalIgnoreCase))
                {
                    return segment.Replace("Controller", "");
                }
            }

            // إذا لم يكن هناك controller، استخدم最后一个 segment
            if (pathSegments.Length > 0)
            {
                var lastSegment = pathSegments.LastOrDefault(s => !string.IsNullOrEmpty(s));
                if (!string.IsNullOrEmpty(lastSegment) && !lastSegment.All(char.IsDigit))
                {
                    return lastSegment;
                }
            }

            return string.Empty;
        }
    }
}
