using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;
using TaskFlow.Application.DTOs.Pagination;

namespace TaskFlow.Application.Queries.Admin;

public class GetAdminTeamsQuery : IQuery<Result<IReadOnlyList<AdminTeamDto>>>
{
    public string? Search { get; set; }
    public bool? IsSuspended { get; set; }
}

public class GetAdminTeamDetailQuery : IQuery<Result<AdminTeamDetailDto>>
{
    public Guid TeamId { get; set; }
}

public class GetAdminUsersQuery : IQuery<Result<PaginatedList<AdminUserDto>>>
{
    public string? Search { get; set; }
    public bool? IsActive { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class GetAuditLogsQuery : IQuery<Result<PaginatedList<AuditLogDto>>>
{
    public string? Action { get; set; }
    public string? TargetType { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public class GetAnnouncementsQuery : IQuery<Result<IReadOnlyList<AnnouncementDto>>>
{
}
