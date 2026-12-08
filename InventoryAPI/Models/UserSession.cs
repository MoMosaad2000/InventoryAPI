using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models.Auth;

[Table("UserSessions")]
public class UserSession
{
    [Key] public int Id { get; set; }
    [Required] public int UserId { get; set; }
    [ForeignKey(nameof(UserId))] public User? User { get; set; }
    [Required, MaxLength(64)] public string SessionKey { get; set; } = string.Empty;
    [MaxLength(200)] public string? IpAddress { get; set; }
    [MaxLength(500)] public string? UserAgent { get; set; }
    [MaxLength(100)] public string? Browser { get; set; }
    [MaxLength(100)] public string? OperatingSystem { get; set; }
    [MaxLength(100)] public string? Device { get; set; }
    public DateTime LoginAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;
    public DateTime? LogoutAt { get; set; }
    public bool IsActive { get; set; } = true;
}
