using InventoryAPI.Data;
using InventoryAPI.Models.Auth;
using InventoryAPI.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/UserSecurity")]
[Authorize(Policy = "AdminOrManager")]
[EnableRateLimiting("sensitive")]
public sealed class UserSecurityController : ControllerBase
{
    private readonly InventoryDbContext _context;

    public UserSecurityController(InventoryDbContext context)
    {
        _context = context;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;

    private bool CanManagePasswords =>
        User.IsInRole("Admin") ||
        User.FindFirst("Permissions")?.Value
            ?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains("*") == true;

    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] SecureAdminResetPasswordDto dto)
    {
        if (!CanManagePasswords)
            return Forbid();

        if (!ModelState.IsValid)
            return ValidationProblem(ModelState);

        var user = await _context.Users.FirstOrDefaultAsync(item => item.Id == id && !item.IsDeleted);
        if (user == null)
            return NotFound(new { success = false, message = "User not found" });

        if (user.IsMaster && id != CurrentUserId)
            return Forbid();

        user.PasswordHash = PasswordHasher.Hash(dto.NewPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutEndAt = null;
        user.IsActive = true;
        user.UpdatedAt = DateTime.UtcNow;
        user.UpdatedByUserId = CurrentUserId;

        var activeSessions = await _context.UserSessions
            .Where(session => session.UserId == id && session.IsActive)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var session in activeSessions)
        {
            session.IsActive = false;
            session.LogoutAt = now;
            session.LastSeenAt = now;
        }

        _context.AuditLogs.Add(new AuditLog
        {
            UserId = CurrentUserId,
            Action = "ADMIN_PASSWORD_RESET_AND_UNLOCK",
            EntityName = "User",
            EntityId = id
        });

        await _context.SaveChangesAsync();
        return Ok(new { success = true });
    }
}

public sealed class SecureAdminResetPasswordDto
{
    [Required]
    [StringLength(128, MinimumLength = 8)]
    public string NewPassword { get; set; } = string.Empty;
}
