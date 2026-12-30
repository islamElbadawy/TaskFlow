using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Admin;

namespace TaskFlow.Application.Queries.Admin;

public class GetAdminTeamsQuery : IQuery<Result<IReadOnlyList<AdminTeamDto>>>
{
    public string? Search { get; set; }
    public bool? IsSuspended { get; set; }
}

public class GetAnnouncementsQuery : IQuery<Result<IReadOnlyList<AnnouncementDto>>>
{
}
