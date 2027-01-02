using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Teams;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Teams;

public class AddTeamMemberCommandHandler : ICommandHandler<AddTeamMemberCommand, Result<TeamMemberDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public AddTeamMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TeamMemberDto>> HandleAsync(AddTeamMemberCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TeamMemberDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!Enum.TryParse<TeamRole>(command.Role, true, out var role) || !Enum.IsDefined(role))
            return Result<TeamMemberDto>.Validation("Role must be one of: Member, Manager, Admin");

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == command.TeamId, t => new { t.Id, t.Name }, cancellationToken)).SingleOrDefault();
        if (team is null)
            return Result<TeamMemberDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TeamMemberDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TeamMemberDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));
        if (access.Value.Role != TeamRole.Admin)
            return Result<TeamMemberDto>.Forbidden("Only team Admins can add members.");

        var email = command.Email.Trim().ToLowerInvariant();
        var user = (await _unitOfWork.Users.ListAsync(
            u => u.Email == email,
            u => new { u.Id, u.FirstName, u.LastName, u.Email, u.IsActive, u.AvatarMediaId },
            cancellationToken)).SingleOrDefault();
        if (user is null)
            return Result<TeamMemberDto>.NotFound("User not found");

        if (!user.IsActive)
            return Result<TeamMemberDto>.Validation("Cannot add an inactive user to a team");

        var exists = await _unitOfWork.TeamMembers.AnyAsync(
            m => m.TeamId == command.TeamId && m.UserId == user.Id, cancellationToken);
        if (exists)
            return Result<TeamMemberDto>.Conflict("User is already a member of this team");

        var membership = new TeamMember
        {
            TeamId = command.TeamId,
            UserId = user.Id,
            Role = role
        };

        var actor = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();

        await _unitOfWork.TeamMembers.AddAsync(membership, cancellationToken);
        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            actor?.Name ?? "Unknown",
            actor?.Email ?? string.Empty,
            AuditActions.TeamMemberAdded,
            AuditTargetTypes.Team,
            team.Id,
            team.Name,
            $"Added {user.FirstName} {user.LastName} ({user.Email}) as {role}"), cancellationToken);
        await _taskNotifications.TeamMemberAddedAsync(actorId, team.Id, team.Name, user.Id, role, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        return Result<TeamMemberDto>.Success(new TeamMemberDto(
            user.Id,
            user.FirstName,
            user.LastName,
            $"{user.FirstName} {user.LastName}",
            user.Email,
            membership.Role.ToString(),
            user.IsActive,
            membership.CreatedAt,
            user.AvatarMediaId != null ? "/api/media/avatars/" + user.AvatarMediaId.Value.ToString() : null));
    }
}

public class UpdateTeamMemberRoleCommandHandler : ICommandHandler<UpdateTeamMemberRoleCommand, Result<TeamMemberDto>>
{
    public const string LastActiveAdminMessage = "Cannot demote the last active Admin of this team";

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public UpdateTeamMemberRoleCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TeamMemberDto>> HandleAsync(UpdateTeamMemberRoleCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TeamMemberDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!Enum.TryParse<TeamRole>(command.Role, true, out var newRole) || !Enum.IsDefined(newRole))
            return Result<TeamMemberDto>.Validation("Role must be one of: Member, Manager, Admin");

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == command.TeamId, t => new { t.Id, t.Name }, cancellationToken)).SingleOrDefault();
        if (team is null)
            return Result<TeamMemberDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TeamMemberDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TeamMemberDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));
        if (access.Value.Role != TeamRole.Admin)
            return Result<TeamMemberDto>.Forbidden("Only team Admins can change member roles.");

        var membership = await _unitOfWork.TeamMembers.FirstOrDefaultAsync(
            m => m.TeamId == command.TeamId && m.UserId == command.UserId, cancellationToken);
        if (membership is null)
            return Result<TeamMemberDto>.NotFound("Team member not found");

        if (membership.Role != newRole)
        {
            if (newRole != TeamRole.Admin &&
                await _unitOfWork.IsLastActiveTeamAdminAsync(command.TeamId, command.UserId, cancellationToken))
                return Result<TeamMemberDto>.Conflict(LastActiveAdminMessage);

            var oldRole = membership.Role;
            membership.Role = newRole;

            var actor = (await _unitOfWork.Users.ListAsync(
                u => u.Id == actorId,
                u => new { Name = u.FirstName + " " + u.LastName, u.Email },
                cancellationToken)).SingleOrDefault();
            var target = (await _unitOfWork.Users.ListAsync(
                u => u.Id == command.UserId,
                u => new { Name = u.FirstName + " " + u.LastName, u.Email },
                cancellationToken)).SingleOrDefault();

            await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
                actorId,
                actor?.Name ?? "Unknown",
                actor?.Email ?? string.Empty,
                AuditActions.TeamRoleChanged,
                AuditTargetTypes.Team,
                team.Id,
                team.Name,
                $"Changed {(target is null ? command.UserId.ToString() : $"{target.Name} ({target.Email})")} role: {oldRole} -> {newRole}"),
                cancellationToken);

            await _taskNotifications.TeamRoleChangedAsync(actorId, team.Id, team.Name, command.UserId, newRole,
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _taskNotifications.PublishAsync(cancellationToken);
        }

        var dto = (await _unitOfWork.TeamMembers.ListAsync(
            m => m.Id == membership.Id,
            m => new TeamMemberDto(
                m.UserId,
                m.User.FirstName,
                m.User.LastName,
                m.User.FirstName + " " + m.User.LastName,
                m.User.Email,
                m.Role.ToString(),
                m.User.IsActive,
                m.CreatedAt,
                m.User.AvatarMediaId != null ? "/api/media/avatars/" + m.User.AvatarMediaId.Value.ToString() : null),
            cancellationToken)).Single();

        return Result<TeamMemberDto>.Success(dto);
    }
}

public class RemoveTeamMemberCommandHandler : ICommandHandler<RemoveTeamMemberCommand, Result<bool>>
{
    public const string LastActiveAdminMessage = "Cannot remove the last active Admin of this team";

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public RemoveTeamMemberCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> HandleAsync(RemoveTeamMemberCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<bool>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == command.TeamId, t => new { t.Id, t.Name }, cancellationToken)).SingleOrDefault();
        if (team is null)
            return Result<bool>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<bool>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<bool>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        var isSelf = command.UserId == actorId;
        if (!isSelf && access.Value.Role != TeamRole.Admin)
            return Result<bool>.Forbidden("Only team Admins can remove other members.");

        var membership = await _unitOfWork.TeamMembers.FirstOrDefaultAsync(
            m => m.TeamId == command.TeamId && m.UserId == command.UserId, cancellationToken);
        if (membership is null)
            return Result<bool>.NotFound("Team member not found");

        if (await _unitOfWork.IsLastActiveTeamAdminAsync(command.TeamId, command.UserId, cancellationToken))
            return Result<bool>.Conflict(LastActiveAdminMessage);

        // Unassign open (non-Done) tasks assigned to this member inside the team.
        var openAssigned = await _unitOfWork.TasksItems.FindAsync(
            t => t.TeamId == command.TeamId && t.AssignedToUserId == command.UserId && t.Status != TaskItemStatus.Done,
            cancellationToken);
        foreach (var task in openAssigned)
            task.AssignTo(null);

        var actor = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();
        var target = (await _unitOfWork.Users.ListAsync(
            u => u.Id == command.UserId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();

        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            actor?.Name ?? "Unknown",
            actor?.Email ?? string.Empty,
            AuditActions.TeamMemberRemoved,
            AuditTargetTypes.Team,
            team.Id,
            team.Name,
            $"Removed {(target is null ? command.UserId.ToString() : $"{target.Name} ({target.Email})")}"),
            cancellationToken);

        await _unitOfWork.TeamMembers.DeleteAsync(membership, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }
}
