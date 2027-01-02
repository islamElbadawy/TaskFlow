using Microsoft.EntityFrameworkCore;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;

namespace TaskFlow.Infrastructure.Data.Queries;

public sealed class DashboardReadStore : IDashboardReadStore
{
    private readonly ApplicationDbContext _db;

    public DashboardReadStore(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyDictionary<Guid, TeamTaskStatsRow>> GetTeamTaskStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> privilegedTeamIds,
        IReadOnlyCollection<Guid> memberTeamIds,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        if (privilegedTeamIds.Count == 0 && memberTeamIds.Count == 0)
            return new Dictionary<Guid, TeamTaskStatsRow>();

        var allActiveTeamIds = privilegedTeamIds.Concat(memberTeamIds).Distinct().ToList();
        var privList = privilegedTeamIds.ToList();

        var rows = await _db.Tasks
            .AsNoTracking()
            .Where(t => allActiveTeamIds.Contains(t.TeamId) &&
                        (privList.Contains(t.TeamId) || t.CreatedByUserId == userId || t.AssignedToUserId == userId))
            .GroupBy(t => t.TeamId)
            .Select(g => new TeamTaskStatsRow(
                g.Key,
                g.Count(t => t.Status == TaskItemStatus.Todo),
                g.Count(t => t.Status == TaskItemStatus.InProgress),
                g.Count(t => t.Status == TaskItemStatus.Done),
                g.Count(t => t.DueDate != null && t.DueDate < utcNow && t.Status != TaskItemStatus.Done)))
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.TeamId);
    }

    public async Task<PersonalTaskStatsRow> GetPersonalTaskStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> activeTeamIds,
        DateTime utcNow,
        DateTime dueSoonEnd,
        CancellationToken cancellationToken = default)
    {
        if (activeTeamIds.Count == 0)
            return new PersonalTaskStatsRow(0, 0, 0, 0, 0, 0);

        var row = await _db.Tasks
            .AsNoTracking()
            .Where(t => activeTeamIds.Contains(t.TeamId) &&
                        (t.CreatedByUserId == userId || t.AssignedToUserId == userId))
            .GroupBy(_ => 1)
            .Select(g => new PersonalTaskStatsRow(
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.Todo),
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.InProgress),
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.Done),
                g.Count(t => t.CreatedByUserId == userId && t.Status != TaskItemStatus.Done),
                g.Count(t => t.DueDate != null && t.DueDate < utcNow && t.Status != TaskItemStatus.Done),
                g.Count(t => t.DueDate != null && t.DueDate >= utcNow && t.DueDate <= dueSoonEnd && t.Status != TaskItemStatus.Done)))
            .FirstOrDefaultAsync(cancellationToken);

        return row ?? new PersonalTaskStatsRow(0, 0, 0, 0, 0, 0);
    }

    public async Task<SingleTeamDashboardStats> GetSingleTeamStatsAsync(
        Guid teamId,
        Guid userId,
        bool isPrivileged,
        DateTime utcNow,
        DateTime dueSoonEnd,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.Tasks
            .AsNoTracking()
            .Where(t => t.TeamId == teamId &&
                        (isPrivileged || t.CreatedByUserId == userId || t.AssignedToUserId == userId))
            .GroupBy(_ => 1)
            .Select(g => new SingleTeamDashboardStats(
                g.Count(t => t.Status == TaskItemStatus.Todo),
                g.Count(t => t.Status == TaskItemStatus.InProgress),
                g.Count(t => t.Status == TaskItemStatus.Done),
                g.Count(t => t.DueDate != null && t.DueDate < utcNow && t.Status != TaskItemStatus.Done),
                g.Count(t => t.DueDate != null && t.DueDate >= utcNow && t.DueDate <= dueSoonEnd && t.Status != TaskItemStatus.Done),
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.Todo),
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.InProgress),
                g.Count(t => t.AssignedToUserId == userId && t.Status == TaskItemStatus.Done),
                g.Count(t => t.CreatedByUserId == userId && t.Status != TaskItemStatus.Done)))
            .FirstOrDefaultAsync(cancellationToken);

        return row ?? new SingleTeamDashboardStats(0, 0, 0, 0, 0, 0, 0, 0, 0);
    }
}
