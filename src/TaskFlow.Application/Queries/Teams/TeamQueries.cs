using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Teams;

namespace TaskFlow.Application.Queries.Teams;

public class GetMyTeamsQuery : IQuery<Result<IReadOnlyList<TeamSummaryDto>>>
{
}

public class GetTeamByIdQuery : IQuery<Result<TeamDetailDto>>
{
    public Guid TeamId { get; set; }
}

public class GetTeamMembersQuery : IQuery<Result<IReadOnlyList<TeamMemberDto>>>
{
    public Guid TeamId { get; set; }
    public bool? ActiveOnly { get; set; }
}

public class GetTeamDashboardQuery : IQuery<Result<TeamDashboardDto>>
{
    public Guid TeamId { get; set; }
}
