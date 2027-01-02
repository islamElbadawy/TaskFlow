namespace TaskFlow.Application.Common.Interfaces;

public sealed record TeamTaskStatsRow(Guid TeamId, int Todo, int InProgress, int Done, int Overdue);

public sealed record PersonalTaskStatsRow(
    int AssignedTodo,
    int AssignedInProgress,
    int AssignedDone,
    int OpenCreated,
    int Overdue,
    int DueSoon);

public sealed record SingleTeamDashboardStats(
    int Todo,
    int InProgress,
    int Done,
    int Overdue,
    int DueSoon,
    int AssignedTodo,
    int AssignedInProgress,
    int AssignedDone,
    int OpenCreated);

/// <summary>SQL-aggregated read queries for dashboards and team summaries (avoids loading task rows into memory).</summary>
public interface IDashboardReadStore
{
    Task<IReadOnlyDictionary<Guid, TeamTaskStatsRow>> GetTeamTaskStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> privilegedTeamIds,
        IReadOnlyCollection<Guid> memberTeamIds,
        DateTime utcNow,
        CancellationToken cancellationToken = default);

    Task<PersonalTaskStatsRow> GetPersonalTaskStatsAsync(
        Guid userId,
        IReadOnlyCollection<Guid> activeTeamIds,
        DateTime utcNow,
        DateTime dueSoonEnd,
        CancellationToken cancellationToken = default);

    Task<SingleTeamDashboardStats> GetSingleTeamStatsAsync(
        Guid teamId,
        Guid userId,
        bool isPrivileged,
        DateTime utcNow,
        DateTime dueSoonEnd,
        CancellationToken cancellationToken = default);
}
