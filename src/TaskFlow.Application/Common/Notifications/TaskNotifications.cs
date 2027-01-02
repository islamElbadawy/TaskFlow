using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Common.Notifications;

/// <summary>
/// Who gets notified about task, comment, and team events, in one place. Rules:
/// <list type="bullet">
/// <item>task assigned → the new assignee (TaskAssigned)</item>
/// <item>status changed to Done → the creator (TaskCompleted)</item>
/// <item>task updated (fields or status) → the assignee (TaskUpdated)</item>
/// <item>comment added → the creator and the assignee (CommentAdded)</item>
/// <item>team member added → the added member (TeamMemberAdded)</item>
/// <item>team role changed → the affected member (TeamRoleChanged)</item>
/// </list>
/// The actor is never notified, and each user gets at most one notification per task per request (the first
/// rule that applies wins, so call the methods in the order above). Notifications are only staged here; the
/// handler saves them with its change and then calls <see cref="PublishAsync"/>.
/// Scoped: one instance per request.
/// </summary>
public sealed class TaskNotifications
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly INotificationService _notificationService;
    private readonly HashSet<(Guid UserId, Guid? TaskId, Guid? TeamId)> _notified = new();
    private string? _actorName;

    public TaskNotifications(IUnitOfWork unitOfWork, INotificationService notificationService)
    {
        _unitOfWork = unitOfWork;
        _notificationService = notificationService;
    }

    public Task TaskAssignedAsync(Guid actorId, Guid teamId, Guid taskId, string title, Guid? assigneeId,
        CancellationToken cancellationToken) =>
        NotifyAsync(assigneeId, actorId, taskId, teamId, NotificationType.TaskAssigned,
            actor => $"{actor} assigned you \"{title}\"", cancellationToken);

    public Task TaskCompletedAsync(Guid actorId, Guid teamId, Guid taskId, string title, Guid creatorId,
        CancellationToken cancellationToken) =>
        NotifyAsync(creatorId, actorId, taskId, teamId, NotificationType.TaskCompleted,
            actor => $"{actor} marked \"{title}\" as done", cancellationToken);

    public Task TaskUpdatedAsync(Guid actorId, Guid teamId, Guid taskId, string title, Guid? assigneeId,
        CancellationToken cancellationToken) =>
        NotifyAsync(assigneeId, actorId, taskId, teamId, NotificationType.TaskUpdated,
            actor => $"{actor} updated \"{title}\"", cancellationToken);

    public Task StatusChangedAsync(Guid actorId, Guid teamId, Guid taskId, string title, Guid? assigneeId,
        TaskItemStatus status, CancellationToken cancellationToken) =>
        NotifyAsync(assigneeId, actorId, taskId, teamId, NotificationType.TaskUpdated,
            actor => $"{actor} moved \"{title}\" to {status}", cancellationToken);

    /// <summary>
    /// <paramref name="task"/> was just moved to a different status (PATCH /status, PATCH /move): Done notifies the
    /// creator, and the assignee is told about the new status.
    /// </summary>
    public async Task StatusChangedAsync(Guid actorId, TaskItem task, CancellationToken cancellationToken)
    {
        if (task.Status == TaskItemStatus.Done)
            await TaskCompletedAsync(actorId, task.TeamId, task.Id, task.Title, task.CreatedByUserId, cancellationToken);
        await StatusChangedAsync(actorId, task.TeamId, task.Id, task.Title, task.AssignedToUserId, task.Status, cancellationToken);
    }

    public async Task CommentAddedAsync(Guid actorId, Guid teamId, Guid taskId, string title, Guid creatorId,
        Guid? assigneeId, CancellationToken cancellationToken)
    {
        foreach (var recipient in new[] { creatorId, assigneeId })
            await NotifyAsync(recipient, actorId, taskId, teamId, NotificationType.CommentAdded,
                actor => $"{actor} commented on \"{title}\"", cancellationToken);
    }

    public Task TeamMemberAddedAsync(Guid actorId, Guid teamId, string teamName, Guid targetUserId, TeamRole role,
        CancellationToken cancellationToken) =>
        NotifyAsync(targetUserId, actorId, null, teamId, NotificationType.TeamMemberAdded,
            actor => $"{actor} added you to \"{teamName}\" as {role}", cancellationToken);

    public Task TeamRoleChangedAsync(Guid actorId, Guid teamId, string teamName, Guid targetUserId, TeamRole newRole,
        CancellationToken cancellationToken) =>
        NotifyAsync(targetUserId, actorId, null, teamId, NotificationType.TeamRoleChanged,
            actor => $"{actor} changed your role in \"{teamName}\" to {newRole}", cancellationToken);

    public Task TeamSuspendedAsync(Guid teamId, string teamName, string reason,
        IEnumerable<Guid> recipientIds, CancellationToken cancellationToken)
    {
        var items = recipientIds.Distinct()
            .Select(recipientId => new NotificationStageItem(
                recipientId,
                NotificationType.TeamSuspended,
                $"Team \"{teamName}\" was suspended: {reason}",
                RelatedTaskId: null,
                RelatedTeamId: teamId))
            .ToList();
        return _notificationService.StageBatchAsync(items, cancellationToken);
    }

    public Task TeamReactivatedAsync(Guid teamId, string teamName,
        IEnumerable<Guid> recipientIds, CancellationToken cancellationToken)
    {
        var items = recipientIds.Distinct()
            .Select(recipientId => new NotificationStageItem(
                recipientId,
                NotificationType.TeamReactivated,
                $"Team \"{teamName}\" has been reactivated",
                RelatedTaskId: null,
                RelatedTeamId: teamId))
            .ToList();
        return _notificationService.StageBatchAsync(items, cancellationToken);
    }

    /// <summary>Pushes what was staged. Call after SaveChanges succeeded.</summary>
    public Task PublishAsync(CancellationToken cancellationToken) =>
        _notificationService.PublishStagedAsync(cancellationToken);

    private async Task NotifyAsync(Guid? recipientId, Guid actorId, Guid? taskId, Guid? teamId, NotificationType type,
        Func<string, string> message, CancellationToken cancellationToken)
    {
        if (recipientId is not { } recipient || recipient == actorId || !_notified.Add((recipient, taskId, teamId)))
            return;

        _actorName ??= (await _unitOfWork.Users.ListAsync(u => u.Id == actorId,
            u => u.FirstName + " " + u.LastName, cancellationToken)).SingleOrDefault() ?? "Someone";

        await _notificationService.StageAsync(recipient, type, message(_actorName), taskId, cancellationToken, teamId);
    }
}
