namespace InventoryAPI.DTOs.Auth;
public class AuthResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? AccessToken { get; set; }
    public string? Token { get; set; }
    public UserDto? User { get; set; }
}
public class UserDto
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string? DisplayName { get; set; }
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = string.Empty;
    public int RoleId { get; set; }
    public bool IsMaster { get; set; }
    public bool IsActive { get; set; }
    public List<string> Permissions { get; set; } = new();
}
public class ChangePasswordDto
{
    public string OldPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}
public class ForgotPasswordDto { public string UsernameOrPhone { get; set; } = string.Empty; }
public class ResetPasswordDto { public string UsernameOrPhone { get; set; } = string.Empty; public string Code { get; set; } = string.Empty; public string NewPassword { get; set; } = string.Empty; }
