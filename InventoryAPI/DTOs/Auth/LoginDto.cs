using System.ComponentModel.DataAnnotations;
namespace InventoryAPI.DTOs.Auth;
public class LoginDto
{
    [Required, MaxLength(100)] public string Username { get; set; } = string.Empty;
    [Required, MinLength(8), MaxLength(128)] public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; } = false;
}
