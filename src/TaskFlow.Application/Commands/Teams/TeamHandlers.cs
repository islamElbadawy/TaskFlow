using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Teams;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Teams;

public class CreateTeamCommandHandler : ICommandHandler<CreateTeamCommand, Result<TeamDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public CreateTeamCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<TeamDetailDto>> HandleAsync(CreateTeamCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TeamDetailDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var creator = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();
        if (creator is null)
            return Result<TeamDetailDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = new Team
        {
            Name = command.Name.Trim(),
            Description = command.Description,
            CreatedByUserId = actorId
        };

        var ownerMembership = new TeamMember
        {
            TeamId = team.Id,
            UserId = actorId,
            Role = TeamRole.Admin
        };

        await _unitOfWork.Teams.AddAsync(team, cancellationToken);
        await _unitOfWork.TeamMembers.AddAsync(ownerMembership, cancellationToken);
        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            creator.Name,
            creator.Email,
            AuditActions.TeamCreated,
            AuditTargetTypes.Team,
            team.Id,
            team.Name), cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<TeamDetailDto>.Success(new TeamDetailDto(
            team.Id,
            team.Name,
            team.Description,
            team.CreatedByUserId,
            creator.Name,
            TeamRole.Admin.ToString(),
            1,
            team.CreatedAt,
            team.UpdatedAt));
    }
}

public class UpdateTeamCommandHandler : ICommandHandler<UpdateTeamCommand, Result<TeamDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public UpdateTeamCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<TeamDetailDto>> HandleAsync(UpdateTeamCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TeamDetailDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = await _unitOfWork.Teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null)
            return Result<TeamDetailDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TeamDetailDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TeamDetailDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));
        if (access.Value.Role != TeamRole.Admin)
            return Result<TeamDetailDto>.Forbidden("Only team Admins can update team details.");

        team.UpdateDetails(command.Name, command.Description);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == team.Id,
            t => new TeamDetailDto(
                t.Id,
                t.Name,
                t.Description,
                t.CreatedByUserId,
                t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                TeamRole.Admin.ToString(),
                t.Members.Count,
                t.CreatedAt,
                t.UpdatedAt),
            cancellationToken)).Single();

        return Result<TeamDetailDto>.Success(detail);
    }
}

public class DeleteTeamCommandHandler : ICommandHandler<DeleteTeamCommand, Result<bool>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public DeleteTeamCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> HandleAsync(DeleteTeamCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<bool>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = await _unitOfWork.Teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null)
            return Result<bool>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<bool>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<bool>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));
        if (access.Value.Role != TeamRole.Admin)
            return Result<bool>.Forbidden("Only team Admins can delete this team.");

        var actor = (await _unitOfWork.Users.ListAsync(
            u => u.Id == actorId,
            u => new { Name = u.FirstName + " " + u.LastName, u.Email },
            cancellationToken)).SingleOrDefault();

        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            actorId,
            actor?.Name ?? "Unknown",
            actor?.Email ?? string.Empty,
            AuditActions.TeamDeleted,
            AuditTargetTypes.Team,
            team.Id,
            team.Name), cancellationToken);

        await _unitOfWork.Teams.DeleteAsync(team, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }
}
