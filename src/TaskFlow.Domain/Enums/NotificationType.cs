namespace TaskFlow.Domain.Enums;

public enum NotificationType
{
    TaskAssigned = 1,
    TaskUpdated = 2,
    TaskCompleted = 3,
    CommentAdded = 4,
    DeadlineApproaching = 5,
    TeamMemberAdded = 6,
    TeamRoleChanged = 7,
    SystemAnnouncement = 8,
    TeamSuspended = 9,
    TeamReactivated = 10,
    Welcome = 11
}