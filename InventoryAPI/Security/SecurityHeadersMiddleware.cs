namespace InventoryAPI.Security;
public class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;
    public SecurityHeadersMiddleware(RequestDelegate next) => _next = next;
    public async Task Invoke(HttpContext context)
    {
        var h = context.Response.Headers;
        h["X-Content-Type-Options"] = "nosniff";
        h["X-Frame-Options"] = "DENY";
        h["Referrer-Policy"] = "strict-origin-when-cross-origin";
        h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        h["Content-Security-Policy"] = "default-src 'self'; img-src 'self' data: blob: https:; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; connect-src 'self' https://areekafarahapi.saudisea.com.sa https://www.arikafarah.com.sa https://arikafarah.com.sa https://farah.saudisea.com.sa http://localhost:5173 https://localhost:5173; frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
        await _next(context);
    }
}
