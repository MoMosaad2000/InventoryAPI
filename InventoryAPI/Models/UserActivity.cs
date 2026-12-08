using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models.Auth;

[Table("UserActivities")]
public class UserActivity
{
    [Key] public int Id { get; set; }
    public int? UserId { get; set; }
    [ForeignKey(nameof(UserId))] public User? User { get; set; }
    public int? UserSessionId { get; set; }
    [ForeignKey(nameof(UserSessionId))] public UserSession? UserSession { get; set; }
    [Required, MaxLength(20)] public string Method { get; set; } = string.Empty;
    [Required, MaxLength(500)] public string Path { get; set; } = string.Empty;
    [MaxLength(120)] public string? Controller { get; set; }
    [MaxLength(120)] public string? Action { get; set; }
    public int StatusCode { get; set; }
    [MaxLength(200)] public string? IpAddress { get; set; }
    [MaxLength(500)] public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
