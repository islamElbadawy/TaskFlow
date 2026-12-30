using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs.Teams;

namespace TaskFlow.Application.Commands.Teams;

public class CreateTeamCommand : ICommand<Result<TeamDetailDto>>
{
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class UpdateTeamCommand : ICommand<Result<TeamDetailDto>>
{
    public Guid TeamId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class DeleteTeamCommand : ICommand<Result<bool>>
{
    public Guid TeamId { get; set; }
}

public class AddTeamMemberCommand : ICommand<Result<TeamMemberDto>>
{
    public Guid TeamId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "Member";
}

public class UpdateTeamMemberRoleCommand : ICommand<Result<TeamMemberDto>>
{
    public Guid TeamId { get; set; }
    public Guid UserId { get; set; }
    public string Role { get; set; } = string.Empty;
}

public class RemoveTeamMemberCommand : ICommand<Result<bool>>
{
    public Guid TeamId { get; set; }
    public Guid UserId { get; set; }
}
