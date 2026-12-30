using TaskFlow.Application.DTOs.Teams;

namespace TaskFlow.Application.DTOs.Dashboard;

/// <summary>
/// GET /api/dashboard: personal multi-team overview for the caller. Lists every team they belong to with
/// role-scoped task counts, plus cross-team personal metrics and recent tasks.
/// </summary>
public record DashboardDto(
    IReadOnlyList<TeamSummaryDto> Teams,
    TaskStatusCountsDto MyAssignedTasks,
    int MyOpenCreatedTasks,
    int OverdueTasks,
    int DueSoonTasks,
    int UnreadNotifications,
    IReadOnlyList<TaskListDto> RecentTasks
);

/// <summary>Task counts per status; <see cref="Total"/> is their sum.</summary>
public record TaskStatusCountsDto(int Total, int Todo, int InProgress, int Done);
