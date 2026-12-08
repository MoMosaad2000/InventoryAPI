using InventoryAPI.Data;
using InventoryAPI.DTOs.Auth;
using InventoryAPI.Models.Auth;
using InventoryAPI.Security;
using InventoryAPI.Services.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace InventoryAPI.Services.Auth;

public class AuthService : IAuthService
{
    private readonly InventoryDbContext _context;
    private readonly IConfiguration _configuration;
    private readonly ISmsSender _smsSender;

    public AuthService(InventoryDbContext context, IConfiguration configuration, ISmsSender smsSender)
    {
        _context = context;
        _configuration = configuration;
        _smsSender = smsSender;
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto, HttpContext httpContext)
    {
        var username = dto.Username?.Trim() ?? string.Empty;

        var user = await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r!.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Username == username && !u.IsDeleted);

        var invalid = new AuthResponseDto { Success = false, Message = "Invalid credentials" };

        if (user == null)
            return invalid;

        if (user.LockoutEndAt.HasValue && user.LockoutEndAt.Value > DateTime.UtcNow)
            return invalid;

        if (!PasswordHasher.Verify(dto.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts += 1;
            if (user.FailedLoginAttempts >= 5)
                user.LockoutEndAt = DateTime.UtcNow.AddYears(100);

            _context.AuditLogs.Add(new AuditLog
            {
                UserId = user.Id,
                Action = "LOGIN_FAILED",
                EntityName = "Auth",
                IpAddress = GetIp(httpContext),
                UserAgent = httpContext.Request.Headers.UserAgent.ToString()
            });

            await _context.SaveChangesAsync();
            return invalid;
        }

        if (!user.IsActive)
            return invalid;

        user.FailedLoginAttempts = 0;
        user.LockoutEndAt = null;
        user.LastLoginAt = DateTime.UtcNow;

        var sessionKey = CreateRandomToken(32);
        var refreshToken = CreateRandomToken(64);

        var refresh = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = Sha256(refreshToken),
            ExpiresAt = DateTime.UtcNow.AddDays(dto.RememberMe ? 14 : 7),
            IpAddress = GetIp(httpContext),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString()
        };

        var session = new UserSession
        {
            UserId = user.Id,
            SessionKey = sessionKey,
            IpAddress = GetIp(httpContext),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString(),
            Browser = GetBrowser(httpContext.Request.Headers.UserAgent.ToString()),
            OperatingSystem = GetOperatingSystem(httpContext.Request.Headers.UserAgent.ToString()),
            Device = GetDevice(httpContext.Request.Headers.UserAgent.ToString()),
            LoginAt = DateTime.UtcNow,
            LastSeenAt = DateTime.UtcNow,
            IsActive = true
        };

        _context.RefreshTokens.Add(refresh);
        _context.UserSessions.Add(session);
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id,
            Action = "LOGIN_SUCCESS",
            EntityName = "Auth",
            IpAddress = GetIp(httpContext),
            UserAgent = refresh.UserAgent
        });

        await _context.SaveChangesAsync();

        var accessToken = GenerateJwtToken(user, sessionKey);
        SetAuthCookies(httpContext, accessToken, refreshToken, dto.RememberMe);

        return new AuthResponseDto
        {
            Success = true,
            Message = "Login success",
            AccessToken = accessToken,
            Token = accessToken,
            User = MapToUserDto(user)
        };
    }

    public async Task<AuthResponseDto> RefreshAsync(HttpContext httpContext)
    {
        var raw = httpContext.Request.Cookies["refreshToken"];
        if (string.IsNullOrWhiteSpace(raw))
            return new AuthResponseDto { Success = false, Message = "Unauthorized" };

        var hash = Sha256(raw);

        var token = await _context.RefreshTokens
            .Include(x => x.User)
                .ThenInclude(u => u!.Role)
                    .ThenInclude(r => r!.RolePermissions)
                        .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(x => x.TokenHash == hash);

        if (token == null || !token.IsActive || token.User == null || !token.User.IsActive || token.User.IsDeleted)
            return new AuthResponseDto { Success = false, Message = "Unauthorized" };

        var newRefresh = CreateRandomToken(64);
        token.RevokedAt = DateTime.UtcNow;
        token.ReplacedByTokenHash = Sha256(newRefresh);

        var sessionKey = httpContext.User.FindFirst("sid")?.Value ?? CreateRandomToken(32);

        _context.RefreshTokens.Add(new RefreshToken
        {
            UserId = token.UserId,
            TokenHash = Sha256(newRefresh),
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            IpAddress = GetIp(httpContext),
            UserAgent = httpContext.Request.Headers.UserAgent.ToString()
        });

        await _context.SaveChangesAsync();

        var accessToken = GenerateJwtToken(token.User, sessionKey);
        SetAuthCookies(httpContext, accessToken, newRefresh, false);

        return new AuthResponseDto
        {
            Success = true,
            Message = "Token refreshed",
            AccessToken = accessToken,
            Token = accessToken,
            User = MapToUserDto(token.User)
        };
    }

    public async Task LogoutAsync(HttpContext httpContext)
    {
        var raw = httpContext.Request.Cookies["refreshToken"];
        if (!string.IsNullOrWhiteSpace(raw))
        {
            var hash = Sha256(raw);
            var token = await _context.RefreshTokens.FirstOrDefaultAsync(x => x.TokenHash == hash && x.RevokedAt == null);
            if (token != null)
                token.RevokedAt = DateTime.UtcNow;
        }

        var sid = httpContext.User.FindFirst("sid")?.Value;
        if (!string.IsNullOrWhiteSpace(sid))
        {
            var session = await _context.UserSessions.FirstOrDefaultAsync(s => s.SessionKey == sid && s.IsActive);
            if (session != null)
            {
                session.IsActive = false;
                session.LogoutAt = DateTime.UtcNow;
                session.LastSeenAt = DateTime.UtcNow;
            }
        }

        await _context.SaveChangesAsync();
        ClearAuthCookies(httpContext);
    }

    public string GenerateJwtToken(User user, string sessionKey)
    {
        var secret = _configuration["Jwt:Secret"] ?? Environment.GetEnvironmentVariable("JWT_SECRET");

        if (string.IsNullOrWhiteSpace(secret) || secret.Length < 32)
            throw new InvalidOperationException("JWT secret must be supplied from User Secrets or Environment Variables and be at least 32 chars.");

        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var permissions = user.Role?.RolePermissions?
            .Select(rp => rp.Permission?.Name ?? string.Empty)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct()
            .ToList() ?? new List<string>();

        if (user.IsMaster)
            permissions.Add("*");

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Username),
            new Claim(ClaimTypes.Role, user.Role?.Name ?? "User"),
            new Claim("Permissions", string.Join(',', permissions.Distinct())),
            new Claim("sid", sessionKey),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var token = new JwtSecurityToken(
            issuer: _configuration["Jwt:Issuer"] ?? "InventoryAPI",
            audience: _configuration["Jwt:Audience"] ?? "InventoryFrontend",
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(20),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public async Task<User?> GetCurrentUserAsync(int userId)
    {
        return await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r!.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
            .FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted);
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto, int currentUserId)
    {
        if (!StrongPassword(dto.Password))
            return new AuthResponseDto { Success = false, Message = "Password does not meet policy" };

        var username = dto.Username?.Trim() ?? string.Empty;

        if (await _context.Users.AnyAsync(u => u.Username == username && !u.IsDeleted))
            return new AuthResponseDto { Success = false, Message = "Invalid request" };

        var user = new User
        {
            Username = username,
            DisplayName = dto.DisplayName,
            PhoneNumber = dto.PhoneNumber,
            PasswordHash = PasswordHasher.Hash(dto.Password),
            RoleId = dto.RoleId,
            IsMaster = dto.IsMaster,
            CreatedAt = DateTime.UtcNow,
            IsActive = true,
            CreatedByUserId = currentUserId
        };

        _context.Users.Add(user);
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = currentUserId,
            Action = "USER_CREATE",
            EntityName = "User",
            NewValues = username
        });

        await _context.SaveChangesAsync();

        return new AuthResponseDto { Success = true, Message = "User created" };
    }

    public async Task<bool> ChangePasswordAsync(int userId, ChangePasswordDto dto)
    {
        if (!StrongPassword(dto.NewPassword))
            return false;

        var user = await _context.Users.FindAsync(userId);

        if (user == null || !PasswordHasher.Verify(dto.OldPassword, user.PasswordHash))
            return false;

        user.PasswordHash = PasswordHasher.Hash(dto.NewPassword);
        user.UpdatedAt = DateTime.UtcNow;

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            Action = "PASSWORD_CHANGE",
            EntityName = "User",
            EntityId = userId
        });

        await _context.SaveChangesAsync();
        return true;
    }

    public async Task RequestPasswordResetAsync(ForgotPasswordDto dto, HttpContext httpContext)
    {
        var key = dto.UsernameOrPhone?.Trim() ?? string.Empty;
        var phoneCandidates = BuildPhoneCandidates(key);

        var user = await _context.Users.FirstOrDefaultAsync(u =>
            (u.Username == key || (u.PhoneNumber != null && phoneCandidates.Contains(u.PhoneNumber))) &&
            u.IsActive &&
            !u.IsDeleted);

        if (user == null || string.IsNullOrWhiteSpace(user.PhoneNumber))
            return;

        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();

        _context.PasswordResetCodes.Add(new PasswordResetCode
        {
            UserId = user.Id,
            CodeHash = Sha256(code),
            ExpiresAt = DateTime.UtcNow.AddMinutes(10),
            IpAddress = GetIp(httpContext)
        });

        await _context.SaveChangesAsync();
        await _smsSender.SendPasswordResetCodeAsync(user.PhoneNumber, code);
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordDto dto, HttpContext httpContext)
    {
        if (!StrongPassword(dto.NewPassword))
            return false;

        var key = dto.UsernameOrPhone?.Trim() ?? string.Empty;
        var phoneCandidates = BuildPhoneCandidates(key);

        var user = await _context.Users.FirstOrDefaultAsync(u =>
            (u.Username == key || (u.PhoneNumber != null && phoneCandidates.Contains(u.PhoneNumber))) &&
            u.IsActive &&
            !u.IsDeleted);

        if (user == null)
            return false;

        var hash = Sha256(dto.Code?.Trim() ?? string.Empty);

        var reset = await _context.PasswordResetCodes
            .OrderByDescending(x => x.Id)
            .FirstOrDefaultAsync(x =>
                x.UserId == user.Id &&
                x.UsedAt == null &&
                x.ExpiresAt > DateTime.UtcNow);

        if (reset == null || reset.Attempts >= 5)
            return false;

        if (reset.CodeHash != hash)
        {
            reset.Attempts++;
            await _context.SaveChangesAsync();
            return false;
        }

        reset.UsedAt = DateTime.UtcNow;
        user.PasswordHash = PasswordHasher.Hash(dto.NewPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutEndAt = null;

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = user.Id,
            Action = "PASSWORD_RESET",
            EntityName = "User",
            EntityId = user.Id,
            IpAddress = GetIp(httpContext)
        });

        await _context.SaveChangesAsync();
        return true;
    }

    private static bool StrongPassword(string p)
    {
        return !string.IsNullOrWhiteSpace(p)
            && p.Length >= 8
            && p.Length <= 128;
    }

    private static List<string> BuildPhoneCandidates(string value)
    {
        var digits = new string((value ?? string.Empty).Where(char.IsDigit).ToArray());
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(value)) result.Add(value.Trim());
        if (string.IsNullOrWhiteSpace(digits)) return result.ToList();

        result.Add(digits);
        if (digits.StartsWith("966") && digits.Length == 12)
        {
            result.Add("+" + digits);
            result.Add("0" + digits[3..]);
            result.Add(digits[3..]);
        }
        else if (digits.StartsWith("0") && digits.Length == 10)
        {
            result.Add("966" + digits[1..]);
            result.Add("+966" + digits[1..]);
            result.Add(digits[1..]);
        }
        else if (digits.StartsWith("5") && digits.Length == 9)
        {
            result.Add("0" + digits);
            result.Add("966" + digits);
            result.Add("+966" + digits);
        }

        return result.ToList();
    }

    private static string GetBrowser(string userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return "Unknown";
        if (userAgent.Contains("Edg/", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
        if (userAgent.Contains("OPR/", StringComparison.OrdinalIgnoreCase)) return "Opera";
        if (userAgent.Contains("Chrome/", StringComparison.OrdinalIgnoreCase)) return "Google Chrome";
        if (userAgent.Contains("Firefox/", StringComparison.OrdinalIgnoreCase)) return "Mozilla Firefox";
        if (userAgent.Contains("Safari/", StringComparison.OrdinalIgnoreCase)) return "Safari";
        return "Other";
    }

    private static string GetOperatingSystem(string userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return "Unknown";
        if (userAgent.Contains("Windows", StringComparison.OrdinalIgnoreCase)) return "Windows";
        if (userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase)) return "Android";
        if (userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase)) return "iOS";
        if (userAgent.Contains("Mac OS", StringComparison.OrdinalIgnoreCase)) return "macOS";
        if (userAgent.Contains("Linux", StringComparison.OrdinalIgnoreCase)) return "Linux";
        return "Other";
    }

    private static string GetDevice(string userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent)) return "Unknown";
        if (userAgent.Contains("Mobile", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("Android", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("iPhone", StringComparison.OrdinalIgnoreCase)) return "Mobile";
        if (userAgent.Contains("iPad", StringComparison.OrdinalIgnoreCase) || userAgent.Contains("Tablet", StringComparison.OrdinalIgnoreCase)) return "Tablet";
        return "Desktop";
    }

    private static string CreateRandomToken(int bytes)
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes));
    }

    private static string Sha256(string input)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
    }

    private static string? GetIp(HttpContext ctx)
    {
        return ctx.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
               ?? ctx.Connection.RemoteIpAddress?.ToString();
    }

    private void SetAuthCookies(HttpContext ctx, string accessToken, string refreshToken, bool remember)
    {
        // Production frontend and API are different origins, so credentials are
        // transported by HttpOnly cookies with SameSite=None + Secure.
        // Insecure cookies are allowed only for an actual localhost request.
        var host = ctx.Request.Host.Host;
        var isLocalhost =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase);

        var allowInsecureLocalhost =
            isLocalhost &&
            _configuration.GetValue<bool>("Auth:AllowInsecureCookiesForLocalhost");

        var secure = !allowInsecureLocalhost;
        var sameSite = allowInsecureLocalhost
            ? SameSiteMode.Lax
            : SameSiteMode.None;

        var accessOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddMinutes(20),
            Path = "/"
        };

        var refreshOptions = new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddDays(remember ? 14 : 7),
            Path = "/api/Auth"
        };

        ctx.Response.Cookies.Append("accessToken", accessToken, accessOptions);
        ctx.Response.Cookies.Append("refreshToken", refreshToken, refreshOptions);
    }

    private void ClearAuthCookies(HttpContext ctx)
    {
        var host = ctx.Request.Host.Host;
        var isLocalhost =
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase);

        var allowInsecureLocalhost =
            isLocalhost &&
            _configuration.GetValue<bool>("Auth:AllowInsecureCookiesForLocalhost");

        var options = new CookieOptions
        {
            HttpOnly = true,
            Secure = !allowInsecureLocalhost,
            SameSite = allowInsecureLocalhost ? SameSiteMode.Lax : SameSiteMode.None,
            IsEssential = true
        };

        ctx.Response.Cookies.Delete(
            "accessToken",
            new CookieOptions
            {
                HttpOnly = options.HttpOnly,
                Secure = options.Secure,
                SameSite = options.SameSite,
                IsEssential = options.IsEssential,
                Path = "/"
            });

        ctx.Response.Cookies.Delete(
            "refreshToken",
            new CookieOptions
            {
                HttpOnly = options.HttpOnly,
                Secure = options.Secure,
                SameSite = options.SameSite,
                IsEssential = options.IsEssential,
                Path = "/api/Auth"
            });
    }

    private static UserDto MapToUserDto(User user)
    {
        var permissions = user.IsMaster
            ? new List<string> { "*" }
            : user.Role?.RolePermissions?
                .Select(rp => rp.Permission?.Name ?? string.Empty)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList() ?? new List<string>();

        return new UserDto
        {
            Id = user.Id,
            Username = user.Username,
            DisplayName = user.DisplayName,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role?.Name ?? string.Empty,
            RoleId = user.RoleId,
            IsMaster = user.IsMaster,
            IsActive = user.IsActive,
            Permissions = permissions
        };
    }
}
