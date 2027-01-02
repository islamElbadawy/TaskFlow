using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Dashboard;
using TaskFlow.Application.DTOs.Teams;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Teams;

public class GetMyTeamsQueryHandler : IQueryHandler<GetMyTeamsQuery, Result<IReadOnlyList<TeamSummaryDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDashboardReadStore _dashboardReadStore;

    public GetMyTeamsQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IDashboardReadStore dashboardReadStore)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _dashboardReadStore = dashboardReadStore;
    }

    public async Task<Result<IReadOnlyList<TeamSummaryDto>>> HandleAsync(GetMyTeamsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var userId))
            return Result<IReadOnlyList<TeamSummaryDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var memberships = await _unitOfWork.TeamMembers.ListAsync(
            m => m.UserId == userId,
            m => new
            {
                m.TeamId,
                m.Role,
                m.Team.Name,
                m.Team.Description,
                MemberCount = m.Team.Members.Count,
                m.Team.CreatedAt,
                m.Team.IsSuspended,
                m.Team.SuspensionReason
            },
            cancellationToken);

        if (memberships.Count == 0)
            return Result<IReadOnlyList<TeamSummaryDto>>.Success([]);

        var now = DateTime.UtcNow;
        var activeMemberships = memberships.Where(m => !m.IsSuspended).ToList();
        var privilegedTeamIds = activeMemberships
            .Where(m => m.Role is TeamRole.Admin or TeamRole.Manager)
            .Select(m => m.TeamId)
            .ToList();
        var memberTeamIds = activeMemberships
            .Where(m => m.Role is not (TeamRole.Admin or TeamRole.Manager))
            .Select(m => m.TeamId)
            .ToList();

        var teamStats = await _dashboardReadStore.GetTeamTaskStatsAsync(
            userId, privilegedTeamIds, memberTeamIds, now, cancellationToken);

        var summaries = memberships
            .OrderBy(m => m.Name)
            .Select(m =>
            {
                if (m.IsSuspended)
                {
                    return new TeamSummaryDto(
                        m.TeamId,
                        m.Name,
                        m.Description,
                        m.Role.ToString(),
                        m.MemberCount,
                        new TaskStatusCountsDto(0, 0, 0, 0),
                        0,
                        m.CreatedAt,
                        true,
                        m.SuspensionReason);
                }

                var stats = teamStats.GetValueOrDefault(m.TeamId);
                var todo = stats?.Todo ?? 0;
                var inProgress = stats?.InProgress ?? 0;
                var done = stats?.Done ?? 0;
                var overdue = stats?.Overdue ?? 0;

                return new TeamSummaryDto(
                    m.TeamId,
                    m.Name,
                    m.Description,
                    m.Role.ToString(),
                    m.MemberCount,
                    new TaskStatusCountsDto(todo + inProgress + done, todo, inProgress, done),
                    overdue,
                    m.CreatedAt,
                    false,
                    null);
            })
            .ToList();

        return Result<IReadOnlyList<TeamSummaryDto>>.Success(summaries);
    }
}

public class GetTeamByIdQueryHandler : IQueryHandler<GetTeamByIdQuery, Result<TeamDetailDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTeamByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<TeamDetailDto>> HandleAsync(GetTeamByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var userId))
            return Result<TeamDetailDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == query.TeamId,
            t => new
            {
                t.Id,
                t.Name,
                t.Description,
                t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                MemberCount = t.Members.Count,
                t.CreatedAt,
                t.UpdatedAt
            },
            cancellationToken)).SingleOrDefault();

        if (team is null)
            return Result<TeamDetailDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(query.TeamId, userId, cancellationToken);
        if (access is null)
            return Result<TeamDetailDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TeamDetailDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        return Result<TeamDetailDto>.Success(new TeamDetailDto(
            team.Id,
            team.Name,
            team.Description,
            team.CreatedByUserId,
            team.CreatedByName,
            access.Value.Role.ToString(),
            team.MemberCount,
            team.CreatedAt,
            team.UpdatedAt));
    }
}

public class GetTeamMembersQueryHandler : IQueryHandler<GetTeamMembersQuery, Result<IReadOnlyList<TeamMemberDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTeamMembersQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<IReadOnlyList<TeamMemberDto>>> HandleAsync(GetTeamMembersQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var userId))
            return Result<IReadOnlyList<TeamMemberDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var lookup = await _unitOfWork.GetTeamAccessWithExistenceAsync(query.TeamId, userId, cancellationToken);
        if (!lookup.Exists)
            return Result<IReadOnlyList<TeamMemberDto>>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = lookup.Access;
        if (access is null)
            return Result<IReadOnlyList<TeamMemberDto>>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<IReadOnlyList<TeamMemberDto>>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        var activeOnly = query.ActiveOnly;
        var members = await _unitOfWork.TeamMembers.ListAsync(
            m => m.TeamId == query.TeamId && (activeOnly == null || m.User.IsActive == activeOnly.Value),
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
            cancellationToken);

        var ordered = members
            .OrderByDescending(m => Enum.Parse<TeamRole>(m.Role))
            .ThenBy(m => m.FullName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return Result<IReadOnlyList<TeamMemberDto>>.Success(ordered);
    }
}

public class GetTeamDashboardQueryHandler : IQueryHandler<GetTeamDashboardQuery, Result<TeamDashboardDto>>
{
    public const int RecentTasksCount = 5;
    public static readonly TimeSpan DueSoonWindow = TimeSpan.FromDays(7);

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDashboardReadStore _dashboardReadStore;

    public GetTeamDashboardQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IDashboardReadStore dashboardReadStore)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _dashboardReadStore = dashboardReadStore;
    }

    public async Task<Result<TeamDashboardDto>> HandleAsync(GetTeamDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var userId))
            return Result<TeamDashboardDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == query.TeamId,
            t => new
            {
                t.Id,
                t.Name,
                t.Description,
                t.CreatedByUserId,
                CreatedByName = t.CreatedBy != null ? t.CreatedBy.FirstName + " " + t.CreatedBy.LastName : null,
                MemberCount = t.Members.Count,
                t.CreatedAt,
                t.UpdatedAt
            },
            cancellationToken)).SingleOrDefault();

        if (team is null)
            return Result<TeamDashboardDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(query.TeamId, userId, cancellationToken);
        if (access is null)
            return Result<TeamDashboardDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TeamDashboardDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        var role = access.Value.Role;
        var isPrivileged = role is TeamRole.Admin or TeamRole.Manager;
        var tasks = _unitOfWork.TasksItems;
        var now = DateTime.UtcNow;
        var dueSoonEnd = now.Add(DueSoonWindow);

        var stats = await _dashboardReadStore.GetSingleTeamStatsAsync(
            query.TeamId, userId, isPrivileged, now, dueSoonEnd, cancellationToken);

        var recent = await tasks.ListAsync(
            t => t.TeamId == query.TeamId && (t.CreatedByUserId == userId || t.AssignedToUserId == userId),
            orderBy: t => t.UpdatedAt ?? t.CreatedAt,
            descending: true,
            skip: 0,
            take: RecentTasksCount,
            selector: TaskProjections.ToListDto(now),
            cancellationToken);

        var teamDto = new TeamDetailDto(
            team.Id,
            team.Name,
            team.Description,
            team.CreatedByUserId,
            team.CreatedByName,
            role.ToString(),
            team.MemberCount,
            team.CreatedAt,
            team.UpdatedAt);

        return Result<TeamDashboardDto>.Success(new TeamDashboardDto(
            teamDto,
            new TaskStatusCountsDto(stats.Todo + stats.InProgress + stats.Done, stats.Todo, stats.InProgress, stats.Done),
            stats.Overdue,
            stats.DueSoon,
            new TaskStatusCountsDto(
                stats.AssignedTodo + stats.AssignedInProgress + stats.AssignedDone,
                stats.AssignedTodo,
                stats.AssignedInProgress,
                stats.AssignedDone),
            stats.OpenCreated,
            recent));
    }
}
