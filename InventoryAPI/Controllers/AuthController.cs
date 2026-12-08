using InventoryAPI.DTOs.Auth;
using InventoryAPI.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;

namespace InventoryAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    [Authorize(Policy = "AdminOrManager")]
    [EnableRateLimiting("sensitive")]
    public async Task<IActionResult> Register([FromBody] RegisterDto dto)
    {
        var currentUserId = int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : 0;
        var result = await _authService.RegisterAsync(dto, currentUserId);

        return result.Success
            ? Ok(new { success = true, data = result })
            : BadRequest(new { success = false, data = result });
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        var result = await _authService.LoginAsync(dto, HttpContext);

        if (!result.Success)
            return Unauthorized(new
            {
                success = false,
                data = new { success = false, message = "Invalid credentials" }
            });

        return Ok(new
        {
            success = true,
            data = new
            {
                result.Success,
                result.Message,
                accessToken = result.AccessToken,
                token = result.Token,
                tokenType = "Bearer",
                expiresInSeconds = 1200,
                result.User
            }
        });
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Refresh()
    {
        var result = await _authService.RefreshAsync(HttpContext);

        if (!result.Success)
            return Unauthorized(new
            {
                success = false,
                data = new { success = false, message = "Unauthorized" }
            });

        return Ok(new
        {
            success = true,
            data = new
            {
                result.Success,
                result.Message,
                accessToken = result.AccessToken,
                token = result.Token,
                tokenType = "Bearer",
                expiresInSeconds = 1200,
                result.User
            }
        });
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout()
    {
        await _authService.LogoutAsync(HttpContext);
        return Ok(new { success = true });
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetCurrentUser()
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized(new { success = false, message = "Unauthorized" });

        var user = await _authService.GetCurrentUserAsync(userId);
        if (user == null)
            return Unauthorized(new { success = false, message = "Unauthorized" });

        var rolePermissions = user.Role?.RolePermissions?
            .Select(rp => rp.Permission?.Name)
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!)
            .Distinct()
            .ToArray() ?? Array.Empty<string>();

        var isMaster = user.IsMaster
            || string.Equals(user.Role?.Name, "Admin", StringComparison.OrdinalIgnoreCase)
            || rolePermissions.Contains("*");

        var permissions = isMaster
            ? rolePermissions.Concat(new[] { "*" }).Distinct().ToArray()
            : rolePermissions;

        return Ok(new
        {
            success = true,
            user = new
            {
                user.Id,
                user.Username,
                user.DisplayName,
                user.PhoneNumber,
                Role = user.Role?.Name,
                user.RoleId,
                IsMaster = isMaster,
                Permissions = permissions
            }
        });
    }

    [HttpPost("change-password")]
    [Authorize]
    [EnableRateLimiting("sensitive")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId))
            return Unauthorized(new { success = false, message = "Unauthorized" });

        var ok = await _authService.ChangePasswordAsync(userId, dto);
        return ok ? Ok(new { success = true }) : BadRequest(new { success = false, message = "Invalid request" });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        await _authService.RequestPasswordResetAsync(dto, HttpContext);
        return Ok(new { success = true, message = "If the account exists, a reset code has been sent." });
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        var ok = await _authService.ResetPasswordAsync(dto, HttpContext);
        return ok ? Ok(new { success = true }) : BadRequest(new { success = false, message = "Invalid request" });
    }
}
