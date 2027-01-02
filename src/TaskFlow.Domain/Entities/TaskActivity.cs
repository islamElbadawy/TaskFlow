using TaskFlow.Domain.Common;

namespace TaskFlow.Domain.Entities;

public class TaskActivity : BaseEntity
{
    public const int MaxActorNameLength = 200;
    public const int MaxActionLength = 48;
    public const int MaxValueLength = 300;

    public Guid TaskId { get; set; }
    public Guid? ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string? FromValue { get; set; }
    public string? ToValue { get; set; }

    public TaskItem Task { get; set; } = null!;
    public User? Actor { get; set; }

    public static TaskActivity Create(
        Guid taskId,
        Guid? actorUserId,
        string actorName,
        string action,
        string? fromValue = null,
        string? toValue = null)
    {
        return new TaskActivity
        {
            TaskId = taskId,
            ActorUserId = actorUserId,
            ActorName = Truncate(actorName, MaxActorNameLength),
            Action = Truncate(action, MaxActionLength),
            FromValue = fromValue is null ? null : Truncate(fromValue, MaxValueLength),
            ToValue = toValue is null ? null : Truncate(toValue, MaxValueLength)
        };
    }

    private static string Truncate(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

public static class TaskActivityActions
{
    public const string TaskCreated = "TaskCreated";
    public const string StatusChanged = "StatusChanged";
    public const string AssigneeChanged = "AssigneeChanged";
    public const string PriorityChanged = "PriorityChanged";
    public const string DueDateChanged = "DueDateChanged";
    public const string TaskUpdated = "TaskUpdated";
    public const string AttachmentUploaded = "AttachmentUploaded";
    public const string AttachmentDeleted = "AttachmentDeleted";
}
