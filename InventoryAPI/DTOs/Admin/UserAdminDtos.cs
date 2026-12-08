using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.DTOs.Admin;

public class CreateUserDto
{
    [Required, MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? DisplayName { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [Required, MinLength(8), MaxLength(128)]
    public string Password { get; set; } = string.Empty;

    public int? RoleId { get; set; }
    public bool IsMaster { get; set; } = false;
    public bool IsActive { get; set; } = true;

    public List<string> Permissions { get; set; } = new();
}

public class UpdateUserDto
{
    [Required, MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? DisplayName { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    public int? RoleId { get; set; }
    public bool IsMaster { get; set; } = false;
    public bool IsActive { get; set; } = true;

    public List<string> Permissions { get; set; } = new();
}

public class AdminResetPasswordDto
{
    [Required, MinLength(8), MaxLength(128)]
    public string NewPassword { get; set; } = string.Empty;
}
