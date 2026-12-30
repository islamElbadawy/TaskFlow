using TaskFlow.Domain.Common;

namespace TaskFlow.Domain.Entities;

public class Team : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public Guid? CreatedByUserId { get; set; }

    public bool IsSuspended { get; set; }
    public string? SuspensionReason { get; set; }
    public DateTime? SuspendedAt { get; set; }
    public Guid? SuspendedByUserId { get; set; }

    public User? CreatedBy { get; set; }
    public User? SuspendedBy { get; set; }
    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();

    public void UpdateDetails(string name, string description)
    {
        Name = name.Trim();
        Description = description;
    }

    public void Suspend(string reason, Guid byUserId, DateTime utcNow)
    {
        IsSuspended = true;
        SuspensionReason = reason.Trim();
        SuspendedAt = utcNow;
        SuspendedByUserId = byUserId;
    }

    public void Unsuspend()
    {
        IsSuspended = false;
        SuspensionReason = null;
        SuspendedAt = null;
        SuspendedByUserId = null;
    }
}
