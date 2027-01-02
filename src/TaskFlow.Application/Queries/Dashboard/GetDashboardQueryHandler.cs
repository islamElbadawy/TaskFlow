using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Dashboard;
using TaskFlow.Application.DTOs.Teams;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Dashboard;

/// <summary>Personal multi-team dashboard overview for the caller.</summary>
public class GetDashboardQueryHandler : IQueryHandler<GetDashboardQuery, Result<DashboardDto>>
{
    public const int RecentTasksCount = 5;
    public static readonly TimeSpan DueSoonWindow = TimeSpan.FromDays(7);

    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly IDashboardReadStore _dashboardReadStore;

    public GetDashboardQueryHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        IDashboardReadStore dashboardReadStore)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _dashboardReadStore = dashboardReadStore;
    }

    public async Task<Result<DashboardDto>> HandleAsync(GetDashboardQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var userId))
            return Result<DashboardDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var now = DateTime.UtcNow;
        var dueSoonEnd = now.Add(DueSoonWindow);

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

        var unread = await _unitOfWork.Notifications.CountAsync(
            n => n.UserId == userId && !n.IsRead, cancellationToken);

        if (memberships.Count == 0)
        {
            return Result<DashboardDto>.Success(new DashboardDto(
                Teams: [],
                MyAssignedTasks: new TaskStatusCountsDto(0, 0, 0, 0),
                MyOpenCreatedTasks: 0,
                OverdueTasks: 0,
                DueSoonTasks: 0,
                UnreadNotifications: unread,
                RecentTasks: []));
        }

        var activeMemberships = memberships.Where(m => !m.IsSuspended).ToList();
        var activeTeamIds = activeMemberships.Select(m => m.TeamId).ToList();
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
        var personalStats = await _dashboardReadStore.GetPersonalTaskStatsAsync(
            userId, activeTeamIds, now, dueSoonEnd, cancellationToken);

        var teams = memberships
            .OrderBy(m => m.Name)
            .Select(m =>
            {
                if (m.IsSuspended)
                {
                    return new TeamSummaryDto(
                        m.TeamId, m.Name, m.Description, m.Role.ToString(), m.MemberCount,
                        new TaskStatusCountsDto(0, 0, 0, 0), 0, m.CreatedAt, true, m.SuspensionReason);
                }

                var stats = teamStats.GetValueOrDefault(m.TeamId);
                var todo = stats?.Todo ?? 0;
                var inProgress = stats?.InProgress ?? 0;
                var done = stats?.Done ?? 0;
                var overdueCount = stats?.Overdue ?? 0;

                return new TeamSummaryDto(
                    m.TeamId,
                    m.Name,
                    m.Description,
                    m.Role.ToString(),
                    m.MemberCount,
                    new TaskStatusCountsDto(todo + inProgress + done, todo, inProgress, done),
                    overdueCount,
                    m.CreatedAt,
                    false,
                    null);
            })
            .ToList();

        var myTodo = personalStats.AssignedTodo;
        var myInProgress = personalStats.AssignedInProgress;
        var myDone = personalStats.AssignedDone;
        var myOpenCreated = personalStats.OpenCreated;
        var overdue = personalStats.Overdue;
        var dueSoon = personalStats.DueSoon;

        var recent = activeTeamIds.Count == 0
            ? []
            : await _unitOfWork.TasksItems.ListAsync(
                t => activeTeamIds.Contains(t.TeamId) && (t.CreatedByUserId == userId || t.AssignedToUserId == userId),
                orderBy: t => t.UpdatedAt ?? t.CreatedAt,
                descending: true,
                skip: 0,
                take: RecentTasksCount,
                selector: TaskProjections.ToListDto(now),
                cancellationToken);

        return Result<DashboardDto>.Success(new DashboardDto(
            Teams: teams,
            MyAssignedTasks: new TaskStatusCountsDto(myTodo + myInProgress + myDone, myTodo, myInProgress, myDone),
            MyOpenCreatedTasks: myOpenCreated,
            OverdueTasks: overdue,
            DueSoonTasks: dueSoon,
            UnreadNotifications: unread,
            RecentTasks: recent));
    }
}
