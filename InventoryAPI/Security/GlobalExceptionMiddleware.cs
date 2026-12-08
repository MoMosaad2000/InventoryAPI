using System.Text.Json;
namespace InventoryAPI.Security;
public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _env;
    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger, IWebHostEnvironment env) { _next = next; _logger = logger; _env = env; }
    public async Task InvokeAsync(HttpContext context)
    {
        try { await _next(context); }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception {TraceId}", context.TraceIdentifier);
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            var payload = new { success = false, message = _env.IsDevelopment() ? ex.Message : "Unexpected server error", traceId = context.TraceIdentifier };
            await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
        }
    }
}
