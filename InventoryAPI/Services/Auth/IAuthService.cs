using InventoryAPI.DTOs.Auth;
using InventoryAPI.Models.Auth;
namespace InventoryAPI.Services.Auth;
public interface IAuthService
{
    Task<AuthResponseDto> LoginAsync(LoginDto dto, HttpContext httpContext);
    Task<AuthResponseDto> RegisterAsync(RegisterDto dto, int currentUserId);
    Task<AuthResponseDto> RefreshAsync(HttpContext httpContext);
    Task LogoutAsync(HttpContext httpContext);
    Task<bool> ChangePasswordAsync(int userId, ChangePasswordDto dto);
    Task RequestPasswordResetAsync(ForgotPasswordDto dto, HttpContext httpContext);
    Task<bool> ResetPasswordAsync(ResetPasswordDto dto, HttpContext httpContext);
    Task<User?> GetCurrentUserAsync(int userId);
}
