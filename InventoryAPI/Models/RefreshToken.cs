using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InventoryAPI.Models.Auth;

[Table("RefreshTokens")]
public class RefreshToken
{
    [Key] public int Id { get; set; }
    [Required] public int UserId { get; set; }
    [ForeignKey(nameof(UserId))] public User? User { get; set; }
    [Required, MaxLength(128)] public string TokenHash { get; set; } = string.Empty;
    [MaxLength(128)] public string? ReplacedByTokenHash { get; set; }
    [MaxLength(200)] public string? IpAddress { get; set; }
    [MaxLength(500)] public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public bool IsRevoked => RevokedAt.HasValue;
    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;
    public bool IsActive => !IsRevoked && !IsExpired;
}
