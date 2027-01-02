using TaskFlow.Domain.Common;
using TaskFlow.Domain.Enums;

namespace TaskFlow.Domain.Entities;

public class TaskItem : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TaskItemStatus Status { get; set; } = TaskItemStatus.Todo;
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;
    public DateTime? DueDate { get; set; }

    /// <summary>Place in its status column on the board, 0 = top. Only the relative order matters (gaps are fine).</summary>
    public int Position { get; set; }

    public Guid TeamId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? AssignedToUserId { get; set; }

    // Navigation properties
    public Team Team { get; set; } = null!;
    public User CreatedBy { get; set; } = null!;
    public User? AssignedTo { get; set; }
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
    public ICollection<MediaAsset> Attachments { get; set; } = new List<MediaAsset>();
    public ICollection<TaskActivity> Activities { get; set; } = new List<TaskActivity>();

    // ---- Permission rules (one place for every task handler, evaluated using caller's TeamRole) ----

    /// <summary>View a task inside its team: Manager/Admin, the creator, or the assignee.</summary>
    public bool CanBeViewedBy(Guid userId, TeamRole role) =>
        role is TeamRole.Admin or TeamRole.Manager || CreatedByUserId == userId || AssignedToUserId == userId;

    /// <summary>Edit every field and (re)assign: the creator, any team Manager or Admin.</summary>
    public bool CanBeEditedBy(Guid userId, TeamRole role) =>
        CreatedByUserId == userId || role is TeamRole.Manager or TeamRole.Admin;

    /// <summary>Change the status: everyone who may edit, plus the assignee.</summary>
    public bool CanChangeStatusBy(Guid userId, TeamRole role) =>
        CanBeEditedBy(userId, role) || AssignedToUserId == userId;

    /// <summary>Delete: the creator or a team Admin.</summary>
    public bool CanBeDeletedBy(Guid userId, TeamRole role) =>
        CreatedByUserId == userId || role == TeamRole.Admin;

    // ---- State changes ----

    public void UpdateDetails(string title, string description, TaskPriority priority, DateTime? dueDate)
    {
        Title = title.Trim();
        Description = description;
        Priority = priority;
        DueDate = dueDate;
    }

    /// <summary>Puts the task in the <paramref name="status"/> column at <paramref name="position"/>.</summary>
    public void MoveTo(TaskItemStatus status, int position)
    {
        Status = status;
        Position = position;
    }

    /// <summary>Assigns the task to <paramref name="userId"/>, or unassigns it when null.</summary>
    public void AssignTo(Guid? userId) => AssignedToUserId = userId;
}
