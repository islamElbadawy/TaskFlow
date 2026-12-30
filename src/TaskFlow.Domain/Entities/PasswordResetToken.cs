using TaskFlow.Domain.Common;

namespace TaskFlow.Domain.Entities;

/// <summary>Single-use password reset token stored as a lowercase SHA-256 hex digest.</summary>
public class PasswordResetToken : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }

    public bool IsUsable(DateTime utcNow) => UsedAt is null && ExpiresAt > utcNow;

    public void MarkUsed(DateTime utcNow) => UsedAt = utcNow;
}
