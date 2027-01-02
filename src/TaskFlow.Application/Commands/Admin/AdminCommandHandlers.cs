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
            var actor = (await _unitOfWork.Users.ListAsync(
                u => u.Id == actorId,
                u => new { Name = u.FirstName + " " + u.LastName, u.Email },
                cancellationToken)).SingleOrDefault();

            await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
                actorId,
                actor?.Name ?? "Super Admin",
                actor?.Email ?? string.Empty,
                command.IsSuspended ? AuditActions.TeamSuspended : AuditActions.TeamReactivated,
                AuditTargetTypes.Team,
                team.Id,
                team.Name,
                command.IsSuspended ? team.SuspensionReason : "Team reactivated"), cancellationToken);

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
                t.CreatedAt,
                t.CreatedByUserId,
                t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                t.CreatedBy != null ? t.CreatedBy.Email : null),
            cancellationToken)).Single();

        return Result<AdminTeamDto>.Success(dto);
    }
}

public class SetUserActiveCommandHandler : ICommandHandler<SetUserActiveCommand, Result<AdminUserDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUserAuthCache _authCache;

    public SetUserActiveCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IUserAuthCache authCache)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _authCache = authCache;
    }

    public async Task<Result<AdminUserDto>> HandleAsync(SetUserActiveCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<AdminUserDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<AdminUserDto>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        if (command.UserId == actorId)
            return Result<AdminUserDto>.Conflict("You cannot change the active status of your own account.");

        var user = await _unitOfWork.Users.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null)
            return Result<AdminUserDto>.NotFound("User not found.");

        if (user.IsSuperAdmin)
            return Result<AdminUserDto>.Conflict("Cannot deactivate or modify another Super Admin account.");

        if (user.IsActive != command.IsActive)
        {
            user.IsActive = command.IsActive;
            if (!command.IsActive)
                user.RevokeTokens();

            var actor = (await _unitOfWork.Users.ListAsync(
                u => u.Id == actorId,
                u => new { Name = u.FirstName + " " + u.LastName, u.Email },
                cancellationToken)).SingleOrDefault();

            await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
                actorId,
                actor?.Name ?? "Super Admin",
                actor?.Email ?? string.Empty,
                command.IsActive ? AuditActions.UserReactivated : AuditActions.UserDeactivated,
                AuditTargetTypes.User,
                user.Id,
                $"{user.FullName} ({user.Email})"), cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            _authCache.Invalidate(user.Id);
        }

        var dto = (await _unitOfWork.Users.ListAsync(
            u => u.Id == user.Id,
            u => new AdminUserDto(
                u.Id,
                u.FirstName,
                u.LastName,
                u.FirstName + " " + u.LastName,
                u.Email,
                u.IsActive,
                u.IsSuperAdmin,
                u.PasswordHash != null && u.PasswordHash != "",
                u.GoogleId != null && u.GoogleId != "",
                u.AvatarMediaId != null ? "/api/media/avatars/" + u.AvatarMediaId.Value.ToString() : null,
                u.TeamMemberships.Count,
                u.CreatedTeams.Count,
                u.CreatedAt),
            cancellationToken)).Single();

        return Result<AdminUserDto>.Success(dto);
    }
}

public class AdminDeleteUserCommandHandler : ICommandHandler<AdminDeleteUserCommand, Result<bool>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IMediaStorage _mediaStorage;
    private readonly IUserAuthCache _authCache;

    public AdminDeleteUserCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IMediaStorage mediaStorage,
        IUserAuthCache authCache)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _mediaStorage = mediaStorage;
        _authCache = authCache;
    }

    public async Task<Result<bool>> HandleAsync(AdminDeleteUserCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<bool>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!await _unitOfWork.IsSuperAdminAsync(actorId, cancellationToken))
            return Result<bool>.Forbidden(TeamAccessExtensions.SuperAdminForbiddenMessage);

        if (command.UserId == actorId)
            return Result<bool>.Conflict("You cannot delete your own account from the admin panel.");

        var user = await _unitOfWork.Users.GetByIdAsync(command.UserId, cancellationToken);
        if (user is null)
            return Result<bool>.NotFound("User not found.");

        if (user.IsSuperAdmin)
            return Result<bool>.Conflict("Cannot delete another Super Admin account.");

        var adminTeamIds = await _unitOfWork.TeamMembers.ListAsync(
            m => m.UserId == user.Id && m.Role == TeamRole.Admin,
            m => m.TeamId,
            cancellationToken);

        foreach (var teamId in adminTeamIds)
        {
            if (await _unitOfWork.IsLastActiveTeamAdminAsync(teamId, user.Id, cancellationToken))
                return Result<bool>.Conflict(
                    "Cannot delete user while they are the last active Admin of a team. Deactivate the account instead.");
        }

        var hasCreatedTasks = await _unitOfWork.TasksItems
            .AnyAsync(t => t.CreatedByUserId == user.Id, cancellationToken);
        var hasComments = await _unitOfWork.Comments
            .AnyAsync(c => c.UserId == user.Id, cancellationToken);

        if (hasCreatedTasks || hasComments)
            return Result<bool>.Conflict(
                "Cannot delete user who has created tasks or comments. Deactivate the account instead.");

        var mediaAssets = await _unitOfWork.MediaAssets.ListAsync(
            m => m.UploadedByUserId == user.Id || m.UserId == user.Id,
            m => new { m.StorageKey, m.ThumbStorageKey, m.PendingTempPath },
            cancellationToken);

        var actor = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();

        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            actor?.Name ?? "Super Admin",
            actor?.Email ?? string.Empty,
            AuditActions.UserDeleted,
            AuditTargetTypes.User,
            user.Id,
            $"{user.FullName} ({user.Email})",
            "Permanently deleted user account"), cancellationToken);

        user.RevokeTokens();
        await _unitOfWork.Users.DeleteAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _authCache.Invalidate(user.Id);

        // Best-effort cleanup of deleted user's media blobs after commit.
        foreach (var asset in mediaAssets)
        {
            await _mediaStorage.TryDeleteRawTempAsync(asset.PendingTempPath, CancellationToken.None);
            if (!string.IsNullOrEmpty(asset.StorageKey))
            {
                var otherRefs = await _unitOfWork.MediaAssets.CountAsync(
                    a => a.StorageKey == asset.StorageKey, CancellationToken.None);
                if (otherRefs == 0)
                {
                    await _mediaStorage.DeleteObjectIfExistsAsync(asset.StorageKey, CancellationToken.None);
                    await _mediaStorage.DeleteObjectIfExistsAsync(asset.ThumbStorageKey, CancellationToken.None);
                }
            }
        }

        return Result<bool>.Success(true);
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

        var creator = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();

        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            creator?.Name ?? "Super Admin",
            creator?.Email ?? string.Empty,
            AuditActions.AnnouncementBroadcast,
            AuditTargetTypes.Announcement,
            announcement.Id,
            announcement.Title,
            $"Audience: {announcement.TargetAudience}, Recipients: {recipients.Count}, Email: {announcement.SendEmail}"),
            cancellationToken);

        var notificationBatch = recipients
            .Select(recipientId => new NotificationStageItem(
                recipientId,
                NotificationType.SystemAnnouncement,
                fullMessage,
                RelatedTaskId: null,
                RelatedTeamId: null,
                SendEmail: command.SendEmail,
                EmailTitle: title,
                EmailBody: body))
            .ToList();
        await _notificationService.StageBatchAsync(notificationBatch, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _notificationService.PublishStagedAsync(cancellationToken);

        var creatorName = creator?.Name;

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
