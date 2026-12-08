using System.ComponentModel.DataAnnotations;

namespace InventoryAPI.DTOs.Admin;

public class UpsertRoleDto
{
    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(250)]
    public string? Description { get; set; }

    public List<int> PermissionIds { get; set; } = new();
}
