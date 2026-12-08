using System.Threading.RateLimiting;
using InventoryAPI.Data;
using InventoryAPI.Middlewares;
using InventoryAPI.Repositories.Auth;
using InventoryAPI.Security;
using InventoryAPI.Services;
using InventoryAPI.Services.Auth;
using InventoryAPI.Services.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

const string CorsPolicyName = "InventoryFrontendCors";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[]
{
    "https://www.arikafarah.com.sa",
    "https://arikafarah.com.sa",
    "https://www.farah.saudisea.com.sa",
    "https://farah.saudisea.com.sa",
    "http://localhost:5173",
    "http://localhost:4173",
    "https://localhost:5173"
};

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy => policy
        .WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

builder.Services.AddHttpClient("basma", c => c.Timeout = TimeSpan.FromSeconds(30));

var jwtSecret = builder.Configuration["Jwt:Secret"] ?? Environment.GetEnvironmentVariable("JWT_SECRET");
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
    throw new InvalidOperationException("JWT:Secret is missing or weak. Put it in User Secrets or environment variable JWT_SECRET.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"] ?? "InventoryAPI",
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"] ?? "InventoryFrontend",
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var cookieToken = context.Request.Cookies["accessToken"];
                if (!string.IsNullOrWhiteSpace(cookieToken)) context.Token = cookieToken;
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOrManager", p => p.RequireAssertion(ctx => ctx.User.IsInRole("Admin") || ctx.User.IsInRole("Manager") || ctx.User.HasClaim("Permissions", "*")));
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context =>
    {
        var refresh = string.Equals(context.Request.Path.Value?.TrimEnd('/'), "/api/Auth/refresh", StringComparison.OrdinalIgnoreCase);
        var source = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            (refresh ? "refresh:" : "login:") + source,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = refresh ? 60 : 5,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
    options.AddFixedWindowLimiter("sensitive", limiter =>
    {
        limiter.PermitLimit = 60;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

builder.Services.Configure<FormOptions>(o =>
{
    o.MultipartBodyLengthLimit = builder.Configuration.GetValue<long?>("Uploads:MaxBytes") ?? 50 * 1024 * 1024;
});

builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ISmsSender, ConsoleSmsSender>();
builder.Services.AddScoped<ISecureFileStorageService, SecureFileStorageService>();
builder.Services.AddScoped<IFifoPricingService, FifoPricingService>();

builder.Services.AddControllers().AddJsonOptions(o => o.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "InventoryAPI", Version = "v2-secure" });
    c.CustomSchemaIds(type => (type.FullName ?? type.Name).Replace("+", "."));
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Description = "JWT is stored in HttpOnly cookie. Swagger can still test with Bearer {token} if needed.", Name = "Authorization", In = ParameterLocation.Header, Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() } });
});

var connection = builder.Configuration.GetConnectionString("DefaultConnection") ?? Environment.GetEnvironmentVariable("MYSQL_CONNECTION");
if (string.IsNullOrWhiteSpace(connection)) throw new InvalidOperationException("DefaultConnection/MYSQL_CONNECTION is missing.");
builder.Services.AddDbContext<InventoryDbContext>(options =>
{
    options.UseMySql(connection, new MySqlServerVersion(new Version(8, 0, 41)), mySqlOptions =>
    {
        mySqlOptions.EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null);
        mySqlOptions.CommandTimeout(180);
    });
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseHttpsRedirection();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Inventory API V1");
    c.RoutePrefix = "swagger";
});

app.UseRouting();
app.UseCors(CorsPolicyName);
app.UseRateLimiter();

var webRootPath = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(webRootPath);
var contentTypeProvider = new FileExtensionContentTypeProvider();
contentTypeProvider.Mappings[".jpg"] = "image/jpeg";
contentTypeProvider.Mappings[".jpeg"] = "image/jpeg";
contentTypeProvider.Mappings[".png"] = "image/png";
contentTypeProvider.Mappings[".webp"] = "image/webp";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = contentTypeProvider });

//Persistent Uploads Root Folder (Serves /Uploads/...)
var uploadsRoot = builder.Configuration["Uploads:RootPath"] ?? @"D:\MMusadFolder\AreekaFarahData\Uploads";
uploadsRoot = Path.GetFullPath(uploadsRoot);
Directory.CreateDirectory(uploadsRoot);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadsRoot),
    RequestPath = "/Uploads",
    ContentTypeProvider = contentTypeProvider,
    ServeUnknownFileTypes = false
});

// Persistent Website Products files live outside the publish directory.
var websiteUploadsRoot = builder.Configuration["Uploads:WebsiteProductsPath"]
    ?? @"D:\MMusadFolder\AreekaFarahData\Uploads\imgWebsite";
websiteUploadsRoot = Path.GetFullPath(websiteUploadsRoot);
Directory.CreateDirectory(websiteUploadsRoot);
Directory.CreateDirectory(Path.Combine(websiteUploadsRoot, "products"));
Directory.CreateDirectory(Path.Combine(websiteUploadsRoot, "galleries"));
Directory.CreateDirectory(Path.Combine(websiteUploadsRoot, "catalogs"));
Directory.CreateDirectory(Path.Combine(websiteUploadsRoot, "qrcodes"));

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(websiteUploadsRoot),
    RequestPath = builder.Configuration["WebsiteProducts:StorageRequestPath"] ?? "/website-uploads",
    ContentTypeProvider = contentTypeProvider,
    ServeUnknownFileTypes = false
});

static bool IsSessionWrite(PathString path)
{
    var value = path.Value?.TrimEnd('/');
    return string.Equals(value, "/api/Auth/login", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "/api/Auth/refresh", StringComparison.OrdinalIgnoreCase);
}

// Keep the existing cookie scopes, flags and lifetimes. For these responses,
// also express the lifetime relative to receipt, independent of clock skew.
app.UseCookiePolicy(new CookiePolicyOptions
{
    OnAppendCookie = c =>
    {
        if (IsSessionWrite(c.Context.Request.Path) &&
            (c.CookieName == "accessToken" || c.CookieName == "refreshToken") &&
            c.CookieOptions.Expires is DateTimeOffset expires &&
            c.CookieOptions.MaxAge is null)
        {
            var remaining = expires - DateTimeOffset.UtcNow;
            c.CookieOptions.MaxAge = remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }
});
app.Use(async (context, next) =>
{
    if (IsSessionWrite(context.Request.Path))
        context.Response.Headers["Cache-Control"] = "no-store";
    await next();
});

static bool ShouldSkipApiResponseMiddleware(HttpContext context)
{
    var path = context.Request.Path.Value ?? string.Empty;
    return IsSessionWrite(context.Request.Path)
        || path.StartsWith("/uploads", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/Uploads", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/website-uploads", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/FinalProduct/image", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/Quotations/image", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/api/PurchaseInvoice/attachment", StringComparison.OrdinalIgnoreCase)
        || path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase);
}

app.UseWhen(context => !ShouldSkipApiResponseMiddleware(context), branch => branch.UseMiddleware<ApiResponseMiddleware>());
app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<UserActivityTrackingMiddleware>();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<InventoryDbContext>();
    if (app.Configuration.GetValue<bool>("Database:AutoMigrate", false))
    {
        await context.Database.MigrateAsync();
        await SeedData.InitializeAsync(context, builder.Configuration);
    }
}

app.Run();