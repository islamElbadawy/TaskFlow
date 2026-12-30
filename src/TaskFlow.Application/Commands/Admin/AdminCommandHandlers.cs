using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Admin;

public class SetTeamSuspendedCommandHandler : ICommandHandler<SetTeamSuspendedCommand, Result<AdminTeamDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public SetTeamSuspendedCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<AdminTeamDto>> HandleAsync(SetTeamSuspendedCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<AdminTeamDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<AdminTeamDto>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var team = await _unitOfWork.Teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null)
            return Result<AdminTeamDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var changed = team.IsSuspended != command.IsSuspended ||
                      (command.IsSuspended && team.SuspensionReason != command.Reason?.Trim());

        if (command.IsSuspended)
            team.Suspend(command.Reason ?? string.Empty, actorId, DateTime.UtcNow);
        else
            team.Unsuspend();

        if (changed)
        {
            var adminIds = await _unitOfWork.TeamMembers.ListAsync(
                m => m.TeamId == team.Id && m.Role == TeamRole.Admin && m.User.IsActive,
                m => m.UserId,
                cancellationToken);

            if (command.IsSuspended)
                await _taskNotifications.TeamSuspendedAsync(team.Id, team.Name, team.SuspensionReason ?? "",
                    adminIds, cancellationToken);
            else
                await _taskNotifications.TeamReactivatedAsync(team.Id, team.Name, adminIds, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var dto = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == team.Id,
            t => new AdminTeamDto(
                t.Id,
                t.Name,
                t.IsSuspended,
                t.SuspensionReason,
                t.SuspendedAt,
                t.Members.Count,
                t.Tasks.Count,
                t.CreatedAt),
            cancellationToken)).Single();

        return Result<AdminTeamDto>.Success(dto);
    }
}

public class BroadcastAnnouncementCommandHandler : ICommandHandler<BroadcastAnnouncementCommand, Result<AnnouncementDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly INotificationService _notificationService;

    public BroadcastAnnouncementCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        INotificationService notificationService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _notificationService = notificationService;
    }

    public async Task<Result<AnnouncementDto>> HandleAsync(BroadcastAnnouncementCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<AnnouncementDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<AnnouncementDto>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        var title = command.Title.Trim();
        var body = command.Message.Trim();
        var fullMessage = $"{title}: {body}";
        if (fullMessage.Length > 500)
            fullMessage = fullMessage[..497] + "...";

        IReadOnlyList<Guid> recipients = command.TargetAudience == BroadcastAnnouncementCommand.TeamAdminsOnly
            ? (await _unitOfWork.TeamMembers.ListAsync(
                m => m.Role == TeamRole.Admin && m.User.IsActive,
                m => m.UserId,
                cancellationToken)).Distinct().ToList()
            : await _unitOfWork.Users.ListAsync(
                u => u.IsActive,
                u => u.Id,
                cancellationToken);

        var announcement = new SystemAnnouncement
        {
            Title = title,
            Message = body,
            TargetAudience = command.TargetAudience,
            SendEmail = command.SendEmail,
            RecipientCount = recipients.Count,
            CreatedByUserId = actorId
        };

        await _unitOfWork.SystemAnnouncements.AddAsync(announcement, cancellationToken);

        foreach (var recipientId in recipients)
        {
            await _notificationService.StageAsync(
                recipientId,
                NotificationType.SystemAnnouncement,
                fullMessage,
                relatedTaskId: null,
                cancellationToken: cancellationToken,
                relatedTeamId: null,
                sendEmail: command.SendEmail,
                emailTitle: title,
                emailBody: body);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notificationService.PublishStagedAsync(cancellationToken);

        var creatorName = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId, u => u.FirstName + " " + u.LastName, cancellationToken)).SingleOrDefault();

        return Result<AnnouncementDto>.Success(new AnnouncementDto(
            announcement.Id,
            announcement.Title,
            announcement.Message,
            announcement.TargetAudience,
            announcement.SendEmail,
            announcement.RecipientCount,
            creatorName,
            announcement.CreatedAt));
    }
}
