using InventoryAPI.Data;
using InventoryAPI.DTOs.Admin;
using InventoryAPI.Models.Auth;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Policy = "AdminOrManager")]
[EnableRateLimiting("sensitive")]
public class UsersController : ControllerBase
{
    private const string DashboardViewPermission = "dashboard:view";
    private const string WebsiteProductsManagePermission = "website-products:manage";

    private readonly InventoryDbContext _context;

    public UsersController(InventoryDbContext context)
    {
        _context = context;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

    private bool CurrentUserIsMaster =>
        User.FindFirst("Permissions")?.Value?.Split(',', StringSplitOptions.RemoveEmptyEntries).Contains("*") == true
        || User.IsInRole("Admin");

    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var users = await _context.Users
            .Include(u => u.Role)
                .ThenInclude(r => r!.RolePermissions)
                    .ThenInclude(rp => rp.Permission)
            .Where(u => !u.IsDeleted)
            .OrderBy(u => u.Username)
            .Select(u => new
            {
                u.Id,
                u.Username,
                u.DisplayName,
                u.PhoneNumber,
                u.RoleId,
                Role = u.Role != null ? u.Role.Name : "",
                IsMaster = u.IsMaster || (u.Role != null && u.Role.Name == "Admin") || (u.Role != null && u.Role.RolePermissions.Any(rp => rp.Permission != null && rp.Permission.Name == "*")),
                u.IsActive,
                u.LastLoginAt,
                u.CreatedAt,
                IsProtected = u.Username.ToLower() == "admin",
                Permissions = u.Role != null
                    ? u.Role.RolePermissions
                        .Where(rp => rp.Permission != null)
                        .Select(rp => rp.Permission!.Name)
                        .ToList()
                    : new List<string>()
            })
            .ToListAsync();

        return Ok(new { success = true, data = users });
    }

    [HttpGet("permissions")]
    public async Task<IActionResult> GetPermissions()
    {
        await EnsureWebsiteDashboardPermissionsExistAsync();

        var permissions = await _context.Permissions
            .AsNoTracking()
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .Select(p => new { p.Id, p.Name, p.Description, p.Category })
            .ToListAsync();

        return Ok(new { success = true, data = permissions });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {
        var username = (dto.Username ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(dto.Password))
            return BadRequest(new { success = false, message = "اسم المستخدم وكلمة المرور مطلوبان" });

        if (!CurrentUserIsMaster && dto.IsMaster)
            return Forbid();

        // Important:
        // The database has a UNIQUE index on Username that also includes soft-deleted users.
        // Therefore we search all rows, including IsDeleted=true.
        var existingUser = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Username == username);

        if (existingUser != null && !existingUser.IsDeleted)
        {
            return Conflict(new
            {
                success = false,
                message = $"اسم المستخدم '{username}' مستخدم بالفعل. اختر اسم مستخدم آخر."
            });
        }

        var role = await ResolveRoleForUserAsync(
            existingUser,
            username,
            dto.IsMaster,
            dto.RoleId,
            dto.Permissions);

        User user;
        string auditAction;

        if (existingUser != null)
        {
            // Restore the old soft-deleted record instead of inserting a duplicate username.
            user = existingUser;
            user.DisplayName = Clean(dto.DisplayName, 150);
            user.PhoneNumber = NormalizePhone(dto.PhoneNumber);
            user.PasswordHash = PasswordHasher.Hash(dto.Password);
            user.RoleId = role.Id;
            user.IsMaster = CurrentUserIsMaster && dto.IsMaster;
            user.IsActive = dto.IsActive;
            user.IsDeleted = false;
            user.FailedLoginAttempts = 0;
            user.LockoutEndAt = null;
            user.UpdatedAt = DateTime.UtcNow;
            user.UpdatedByUserId = CurrentUserId;
            auditAction = "USER_RESTORE";
        }
        else
        {
            user = new User
            {
                Username = username,
                DisplayName = Clean(dto.DisplayName, 150),
                PhoneNumber = NormalizePhone(dto.PhoneNumber),
                PasswordHash = PasswordHasher.Hash(dto.Password),
                RoleId = role.Id,
                IsMaster = CurrentUserIsMaster && dto.IsMaster,
                IsActive = dto.IsActive,
                IsDeleted = false,
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = CurrentUserId
            };

            _context.Users.Add(user);
            auditAction = "USER_CREATE";
        }

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsDuplicateUsernameException(ex))
        {
            _context.ChangeTracker.Clear();

            return Conflict(new
            {
                success = false,
                message = $"اسم المستخدم '{username}' مستخدم بالفعل. اختر اسم مستخدم آخر."
            });
        }

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = auditAction,
            EntityName = "User",
            EntityId = user.Id,
            NewValues = $"Username={username};IsMaster={user.IsMaster};IsActive={user.IsActive}",
            IpAddress = GetIp(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await _context.SaveChangesAsync();

        return Ok(new
        {
            success = true,
            message = existingUser != null
                ? "تمت استعادة المستخدم المحذوف وتحديث بياناته بنجاح"
                : "تم إنشاء المستخدم بنجاح",
            data = new { user.Id }
        });
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateUserDto dto)
    {
        var user = await _context.Users
            .Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted);

        if (user == null)
            return NotFound(new { success = false, message = "Not found" });

        if (id == CurrentUserId && !dto.IsActive)
            return BadRequest(new { success = false, message = "Cannot disable yourself" });

        if ((user.IsMaster || dto.IsMaster) && !CurrentUserIsMaster)
            return Forbid();

        var username = (dto.Username ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(username))
            return BadRequest(new { success = false, message = "Invalid request" });

        if (await _context.Users.AnyAsync(u => u.Id != id && u.Username == username))
        {
            return Conflict(new
            {
                success = false,
                message = $"اسم المستخدم '{username}' مستخدم بالفعل. اختر اسم مستخدم آخر."
            });
        }

        var oldValues = $"Username={user.Username};RoleId={user.RoleId};IsActive={user.IsActive};IsMaster={user.IsMaster}";

        var role = await ResolveRoleForUserAsync(user, username, dto.IsMaster, dto.RoleId, dto.Permissions);

        user.Username = username;
        user.DisplayName = Clean(dto.DisplayName, 150);
        user.PhoneNumber = NormalizePhone(dto.PhoneNumber);
        user.RoleId = role.Id;
        user.IsActive = dto.IsActive;
        user.IsMaster = CurrentUserIsMaster && dto.IsMaster;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedByUserId = CurrentUserId;

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = "USER_UPDATE",
            EntityName = "User",
            EntityId = user.Id,
            OldValues = oldValues,
            NewValues = $"Username={user.Username};RoleId={user.RoleId};IsActive={user.IsActive};IsMaster={user.IsMaster}",
            IpAddress = GetIp(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> AdminResetPassword(int id, [FromBody] AdminResetPasswordDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.NewPassword) || dto.NewPassword.Length < 8)
            return BadRequest(new { success = false, message = "Password must be at least 8 characters" });

        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted);

        if (user == null)
            return NotFound(new { success = false, message = "Not found" });

        if (user.IsMaster && !CurrentUserIsMaster)
            return Forbid();

        user.PasswordHash = PasswordHasher.Hash(dto.NewPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutEndAt = null;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedByUserId = CurrentUserId;

        // Security: changing a password invalidates all active sessions for that user.
        // This prevents an already-issued session from remaining usable after an admin reset.
        var now = DateTime.UtcNow;
        await _context.UserSessions
            .Where(s => s.UserId == id && s.IsActive)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(s => s.IsActive, false)
                .SetProperty(s => s.LogoutAt, now)
                .SetProperty(s => s.LastSeenAt, now));

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = "ADMIN_PASSWORD_RESET",
            EntityName = "User",
            EntityId = user.Id,
            IpAddress = GetIp(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted);

        if (user == null)
            return NotFound(new { success = false, message = "Not found" });

        if (IsProtectedAdmin(user))
        {
            return BadRequest(new
            {
                success = false,
                message = "حساب admin الأساسي محمي ولا يمكن حذفه."
            });
        }

        if (id == CurrentUserId)
            return BadRequest(new { success = false, message = "لا يمكنك حذف حسابك الحالي" });

        if (user.IsMaster && !CurrentUserIsMaster)
            return Forbid();

        user.IsDeleted = true;
        user.IsActive = false;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedByUserId = CurrentUserId;

        _context.UserSessions
            .Where(s => s.UserId == id && s.IsActive)
            .ExecuteUpdate(setters => setters
                .SetProperty(s => s.IsActive, false)
                .SetProperty(s => s.LogoutAt, DateTime.UtcNow));

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = "USER_DELETE",
            EntityName = "User",
            EntityId = user.Id,
            IpAddress = GetIp(),
            UserAgent = Request.Headers.UserAgent.ToString()
        });

        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }

    private async Task<Role> ResolveRoleForUserAsync(User? user, string username, bool isMaster, int? requestedRoleId, List<string>? permissionNames)
    {
        var names = NormalizePermissions(permissionNames);

        // Website dashboard access is isolated from inventory/warehouse permissions.
        // A website marketer only receives these website/dashboard permissions.
        if (names.Contains(WebsiteProductsManagePermission))
        {
            names.Add(DashboardViewPermission);
        }

        if (CurrentUserIsMaster && isMaster)
        {
            names.Add("*");
        }

        if (names.Count == 0 && requestedRoleId.HasValue)
        {
            var existing = await _context.Roles.FirstOrDefaultAsync(r => r.Id == requestedRoleId.Value);
            if (existing != null)
                return existing;
        }

        if (names.Count == 0)
        {
            names.Add(DashboardViewPermission);
        }

        var roleName = user?.Role?.Name;

        if (string.IsNullOrWhiteSpace(roleName) || IsBuiltInRole(roleName))
        {
            var generatedRoleName = $"User_{SafeRoleName(username)}_{Guid.NewGuid():N}";
            roleName = generatedRoleName.Length <= 50 ? generatedRoleName : generatedRoleName[..50];
        }

        var role = await _context.Roles
            .Include(r => r.RolePermissions)
            .FirstOrDefaultAsync(r => r.Name == roleName);

        if (role == null)
        {
            role = new Role
            {
                Name = roleName,
                Description = $"Custom permissions for {username}"
            };
            _context.Roles.Add(role);
            await _context.SaveChangesAsync();
        }

        await EnsureRolePermissionsAsync(role, names);
        return role;
    }

    private async Task EnsureRolePermissionsAsync(Role role, HashSet<string> permissionNames)
    {
        var existingPermissions = await _context.Permissions
            .Where(p => permissionNames.Contains(p.Name))
            .ToListAsync();

        var existingNames = existingPermissions.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var name in permissionNames.Where(p => !existingNames.Contains(p)))
        {
            var permission = new Permission
            {
                Name = name,
                Description = name == "*" ? "Master permission" : name,
                Category = ResolvePermissionCategory(name)
            };
            _context.Permissions.Add(permission);
            existingPermissions.Add(permission);
        }

        await _context.SaveChangesAsync();

        var current = await _context.RolePermissions
            .Where(rp => rp.RoleId == role.Id)
            .ToListAsync();

        _context.RolePermissions.RemoveRange(current);

        foreach (var permission in existingPermissions)
        {
            _context.RolePermissions.Add(new RolePermission
            {
                RoleId = role.Id,
                PermissionId = permission.Id
            });
        }

        await _context.SaveChangesAsync();
    }

    private async Task EnsureWebsiteDashboardPermissionsExistAsync()
    {
        var required = new[]
        {
            new
            {
                Name = DashboardViewPermission,
                Description = "Access internal dashboard",
                Category = "General"
            },
            new
            {
                Name = WebsiteProductsManagePermission,
                Description = "Manage website products",
                Category = "Website"
            }
        };

        var names = required.Select(item => item.Name).ToArray();
        var existing = await _context.Permissions
            .Where(permission => names.Contains(permission.Name))
            .Select(permission => permission.Name)
            .ToListAsync();

        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var item in required.Where(item => !existingSet.Contains(item.Name)))
        {
            _context.Permissions.Add(new Permission
            {
                Name = item.Name,
                Description = item.Description,
                Category = item.Category
            });
        }

        if (_context.ChangeTracker.HasChanges())
        {
            await _context.SaveChangesAsync();
        }
    }

    private static HashSet<string> NormalizePermissions(IEnumerable<string>? values)
    {
        return (values ?? Enumerable.Empty<string>())
            .Select(v => (v ?? string.Empty).Trim())
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Where(v => v.Length <= 100)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static string ResolvePermissionCategory(string permission)
    {
        if (permission == "*") return "System";
        if (permission.Contains("website", StringComparison.OrdinalIgnoreCase)) return "Website";
        if (permission.Contains("stock", StringComparison.OrdinalIgnoreCase) || permission.Contains("warehouse", StringComparison.OrdinalIgnoreCase)) return "Inventory";
        if (permission.Contains("sales", StringComparison.OrdinalIgnoreCase) || permission.Contains("quotation", StringComparison.OrdinalIgnoreCase)) return "Sales";
        if (permission.Contains("operation", StringComparison.OrdinalIgnoreCase) || permission.Contains("cost", StringComparison.OrdinalIgnoreCase)) return "Production";
        if (permission.Contains("user", StringComparison.OrdinalIgnoreCase) || permission.Contains("role", StringComparison.OrdinalIgnoreCase) || permission.Contains("audit", StringComparison.OrdinalIgnoreCase)) return "Security";
        return "General";
    }

    private static bool IsBuiltInRole(string roleName)
    {
        var value = roleName.Trim().ToLowerInvariant();
        return value is "admin" or "owner" or "manager" or "accountant" or "storekeeper" or "salesrep" or "carpenter" or "user";
    }

    private static string SafeRoleName(string value)
    {
        var safe = new string(value.Where(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-').ToArray());
        return string.IsNullOrWhiteSpace(safe) ? "User" : safe;
    }

    private static string? Clean(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var cleaned = value.Trim();
        return cleaned.Length <= max ? cleaned : cleaned[..max];
    }

    private static string? NormalizePhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        var digits = new string(phone.Where(char.IsDigit).ToArray());

        if (digits.StartsWith("966") && digits.Length == 12)
            return digits;

        if (digits.StartsWith("0") && digits.Length == 10)
            return "966" + digits[1..];

        if (digits.Length == 9 && digits.StartsWith("5"))
            return "966" + digits;

        return digits.Length > 0 ? digits : null;
    }

    private static bool IsProtectedAdmin(User user)
    {
        return string.Equals(
            user.Username?.Trim(),
            "admin",
            StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDuplicateUsernameException(DbUpdateException exception)
    {
        var message = exception.InnerException?.Message ?? exception.Message;

        return message.Contains("IX_Users_Username", StringComparison.OrdinalIgnoreCase)
            || (message.Contains("Duplicate entry", StringComparison.OrdinalIgnoreCase)
                && message.Contains("Username", StringComparison.OrdinalIgnoreCase));
    }

    private string? GetIp()
    {
        return Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
               ?? HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}
