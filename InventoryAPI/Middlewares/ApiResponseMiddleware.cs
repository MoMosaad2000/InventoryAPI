using System.Text.Json;

namespace InventoryAPI.Middlewares
{
    public class ApiResponseMiddleware
    {
        private readonly RequestDelegate _next;

        public ApiResponseMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task Invoke(HttpContext context)
        {
            var originalBody = context.Response.Body;

            await using var memStream = new MemoryStream();
            context.Response.Body = memStream;

            try
            {
                await _next(context);

                memStream.Position = 0;

                // رجّع الـ body الأصلي قبل أي كتابة على الريسبونس الحقيقي
                context.Response.Body = originalBody;

                // ممنوع نغلف ردود فاضية أو 204/304
                if (context.Response.StatusCode == StatusCodes.Status204NoContent ||
                    context.Response.StatusCode == StatusCodes.Status304NotModified ||
                    memStream.Length == 0)
                {
                    context.Response.Headers.Remove("Content-Length");
                    return;
                }

                var contentType = context.Response.ContentType ?? "";

                // ممنوع نلمس ملفات / صور / PDF / octet-stream
                if (contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
                    contentType.Contains("application/pdf", StringComparison.OrdinalIgnoreCase) ||
                    contentType.Contains("application/vnd.openxmlformats-officedocument", StringComparison.OrdinalIgnoreCase) ||
                    contentType.Contains("application/octet-stream", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.Headers.Remove("Content-Length");
                    await memStream.CopyToAsync(originalBody);
                    return;
                }

                using var reader = new StreamReader(memStream);
                var body = await reader.ReadToEndAsync();

                if (string.IsNullOrWhiteSpace(body))
                {
                    context.Response.Headers.Remove("Content-Length");
                    return;
                }

                // لو الرد مش JSON، رجّعه زي ما هو
                object? json;
                try
                {
                    json = JsonSerializer.Deserialize<object>(body);
                }
                catch
                {
                    context.Response.Headers.Remove("Content-Length");
                    await context.Response.WriteAsync(body);
                    return;
                }

                // لو الرد متغلف قبل كده success/data متغلفوش تاني
                if (json is JsonElement element &&
                    element.ValueKind == JsonValueKind.Object &&
                    element.TryGetProperty("success", out _) &&
                    element.TryGetProperty("data", out _))
                {
                    context.Response.Headers.Remove("Content-Length");
                    context.Response.ContentType = "application/json; charset=utf-8";
                    await context.Response.WriteAsync(body);
                    return;
                }

                var wrapped = new
                {
                    success = context.Response.StatusCode < 400,
                    data = json
                };

                var output = JsonSerializer.Serialize(wrapped);

                // أهم سطر: امسح Content-Length القديم
                // لأن الـ output الجديد حجمه مختلف عن رد الكنترولر الأصلي
                // وده كان سبب Response Content-Length mismatch
                context.Response.Headers.Remove("Content-Length");
                context.Response.ContentType = "application/json; charset=utf-8";

                await context.Response.WriteAsync(output);
            }
            finally
            {
                context.Response.Body = originalBody;
            }
        }
    }
}

