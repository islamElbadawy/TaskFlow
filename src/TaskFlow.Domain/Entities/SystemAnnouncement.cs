using TaskFlow.Domain.Common;

namespace TaskFlow.Domain.Entities;

public class SystemAnnouncement : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string TargetAudience { get; set; } = "AllActiveUsers";
    public bool SendEmail { get; set; }
    public int RecipientCount { get; set; }
    public Guid? CreatedByUserId { get; set; }

    public User? CreatedBy { get; set; }
}
