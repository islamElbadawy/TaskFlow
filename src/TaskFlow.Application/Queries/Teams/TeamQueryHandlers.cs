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

    public GetMyTeamsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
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
        var teamIds = memberships.Select(m => m.TeamId).ToList();
        var taskRows = await _unitOfWork.TasksItems.ListAsync(
            t => teamIds.Contains(t.TeamId),
            t => new { t.TeamId, t.Status, t.DueDate, t.CreatedByUserId, t.AssignedToUserId },
            cancellationToken);

        var summaries = memberships
            .OrderBy(m => m.Name)
            .Select(m =>
            {
                var isPrivileged = m.Role is TeamRole.Admin or TeamRole.Manager;
                var visible = taskRows.Where(t =>
                    t.TeamId == m.TeamId &&
                    (isPrivileged || t.CreatedByUserId == userId || t.AssignedToUserId == userId)).ToList();

                var todo = visible.Count(t => t.Status == TaskItemStatus.Todo);
                var inProgress = visible.Count(t => t.Status == TaskItemStatus.InProgress);
                var done = visible.Count(t => t.Status == TaskItemStatus.Done);
                var overdue = visible.Count(t =>
                    t.DueDate != null && t.DueDate < now && t.Status != TaskItemStatus.Done);

                return new TeamSummaryDto(
                    m.TeamId,
                    m.Name,
                    m.Description,
                    m.Role.ToString(),
                    m.MemberCount,
                    m.IsSuspended
                        ? new TaskStatusCountsDto(0, 0, 0, 0)
                        : new TaskStatusCountsDto(todo + inProgress + done, todo, inProgress, done),
                    m.IsSuspended ? 0 : overdue,
                    m.CreatedAt,
                    m.IsSuspended,
                    m.SuspensionReason);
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

        var teamExists = await _unitOfWork.Teams.AnyAsync(t => t.Id == query.TeamId, cancellationToken);
        if (!teamExists)
            return Result<IReadOnlyList<TeamMemberDto>>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(query.TeamId, userId, cancellationToken);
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

    public GetTeamDashboardQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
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

        var byStatus = await tasks.CountByAsync(
            t => t.TeamId == query.TeamId &&
                 (isPrivileged || t.CreatedByUserId == userId || t.AssignedToUserId == userId),
            t => t.Status,
            cancellationToken);

        var overdue = await tasks.CountAsync(
            t => t.TeamId == query.TeamId &&
                 (isPrivileged || t.CreatedByUserId == userId || t.AssignedToUserId == userId) &&
                 t.DueDate != null && t.DueDate < now && t.Status != TaskItemStatus.Done,
            cancellationToken);

        var dueSoon = await tasks.CountAsync(
            t => t.TeamId == query.TeamId &&
                 (isPrivileged || t.CreatedByUserId == userId || t.AssignedToUserId == userId) &&
                 t.DueDate != null && t.DueDate >= now && t.DueDate <= dueSoonEnd && t.Status != TaskItemStatus.Done,
            cancellationToken);

        var assignedByStatus = await tasks.CountByAsync(
            t => t.TeamId == query.TeamId && t.AssignedToUserId == userId,
            t => t.Status,
            cancellationToken);

        var openCreated = await tasks.CountAsync(
            t => t.TeamId == query.TeamId && t.CreatedByUserId == userId && t.Status != TaskItemStatus.Done,
            cancellationToken);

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
            ToStatusCounts(byStatus),
            overdue,
            dueSoon,
            ToStatusCounts(assignedByStatus),
            openCreated,
            recent));
    }

    private static TaskStatusCountsDto ToStatusCounts(IReadOnlyDictionary<TaskItemStatus, int> byStatus)
    {
        var todo = byStatus.GetValueOrDefault(TaskItemStatus.Todo);
        var inProgress = byStatus.GetValueOrDefault(TaskItemStatus.InProgress);
        var done = byStatus.GetValueOrDefault(TaskItemStatus.Done);
        return new TaskStatusCountsDto(todo + inProgress + done, todo, inProgress, done);
    }
}
