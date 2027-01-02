using TaskFlow.Domain.Common;

namespace TaskFlow.Domain.Entities;

public class AuditLog : BaseEntity
{
    public const int MaxActorNameLength = 200;
    public const int MaxActorEmailLength = 255;
    public const int MaxActionLength = 64;
    public const int MaxTargetTypeLength = 32;
    public const int MaxTargetLabelLength = 255;
    public const int MaxDetailsLength = 1000;

    public Guid? ActorUserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string ActorEmail { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string TargetType { get; set; } = string.Empty;
    public Guid? TargetId { get; set; }
    public string? TargetLabel { get; set; }
    public string? Details { get; set; }

    public User? Actor { get; set; }

    public static AuditLog Create(
        Guid? actorUserId,
        string actorName,
        string actorEmail,
        string action,
        string targetType,
        Guid? targetId,
        string? targetLabel,
        string? details = null)
    {
        return new AuditLog
        {
            ActorUserId = actorUserId,
            ActorName = Truncate(actorName, MaxActorNameLength),
            ActorEmail = Truncate(actorEmail, MaxActorEmailLength),
            Action = Truncate(action, MaxActionLength),
            TargetType = Truncate(targetType, MaxTargetTypeLength),
            TargetId = targetId,
            TargetLabel = targetLabel is null ? null : Truncate(targetLabel, MaxTargetLabelLength),
            Details = details is null ? null : Truncate(details, MaxDetailsLength)
        };
    }

    private static string Truncate(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}

public static class AuditActions
{
    public const string TeamCreated = "TeamCreated";
    public const string TeamDeleted = "TeamDeleted";
    public const string TeamSuspended = "TeamSuspended";
    public const string TeamReactivated = "TeamReactivated";
    public const string TeamMemberAdded = "TeamMemberAdded";
    public const string TeamMemberRemoved = "TeamMemberRemoved";
    public const string TeamRoleChanged = "TeamRoleChanged";
    public const string UserRegistered = "UserRegistered";
    public const string UserDeactivated = "UserDeactivated";
    public const string UserReactivated = "UserReactivated";
    public const string UserDeleted = "UserDeleted";
    public const string UserDeletedSelf = "UserDeletedSelf";
    public const string AnnouncementBroadcast = "AnnouncementBroadcast";
}

public static class AuditTargetTypes
{
    public const string Team = "Team";
    public const string User = "User";
    public const string Announcement = "Announcement";
}
