using TaskFlow.Application.DTOs.Dashboard;

namespace TaskFlow.Application.DTOs.Teams;

/// <summary>Summary of a team shown on the caller's personal multi-team dashboard.</summary>
public record TeamSummaryDto(
    Guid Id,
    string Name,
    string Description,
    string MyRole,
    int MemberCount,
    TaskStatusCountsDto Tasks,
    int OverdueTasks,
    DateTime CreatedAt,
    bool IsSuspended = false,
    string? SuspensionReason = null
);

/// <summary>Detailed team view including the caller's role inside the team.</summary>
public record TeamDetailDto(
    Guid Id,
    string Name,
    string Description,
    Guid? CreatedByUserId,
    string? CreatedByName,
    string MyRole,
    int MemberCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

/// <summary>A user's membership entry in a team.</summary>
public record TeamMemberDto(
    Guid UserId,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    DateTime JoinedAt,
    string? AvatarUrl = null
);

/// <summary>GET /api/teams/{teamId}/dashboard: overview scoped to a single team.</summary>
public record TeamDashboardDto(
    TeamDetailDto Team,
    TaskStatusCountsDto Tasks,
    int OverdueTasks,
    int DueSoonTasks,
    TaskStatusCountsDto MyAssignedTasks,
    int MyOpenCreatedTasks,
    IReadOnlyList<TaskListDto> RecentTasks
);
