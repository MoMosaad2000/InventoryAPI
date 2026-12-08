using System.ComponentModel.DataAnnotations;
namespace InventoryAPI.DTOs.Auth;
public class RegisterDto
{
    [Required, MaxLength(100)] public string Username { get; set; } = string.Empty;
    [MaxLength(150)] public string? DisplayName { get; set; }
    [MaxLength(30)] public string? PhoneNumber { get; set; }
    [Required, MinLength(12), MaxLength(128)] public string Password { get; set; } = string.Empty;
    [Required] public int RoleId { get; set; }
    public bool IsMaster { get; set; }
}
