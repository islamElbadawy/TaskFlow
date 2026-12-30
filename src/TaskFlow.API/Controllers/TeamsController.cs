using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Commands.Teams;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Queries.Teams;

namespace TaskFlow.API.Controllers;

[Authorize]
[ApiController]
[Route("api/teams")]
public class TeamsController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly IQueryDispatcher _queryDispatcher;

    public TeamsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
    }

    /// <summary>Lists all teams the caller belongs to with their role and role-scoped task counts.</summary>
    [HttpGet]
    public async Task<IActionResult> GetMyTeams()
    {
        var result = await _queryDispatcher.DispatchAsync(new GetMyTeamsQuery(), HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Creates a new team; the caller becomes its Admin automatically.</summary>
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTeamCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Returns team details for a member (403 non-member, 404 unknown team).</summary>
    [HttpGet("{teamId:guid}")]
    public async Task<IActionResult> GetById(Guid teamId)
    {
        var result = await _queryDispatcher.DispatchAsync(new GetTeamByIdQuery { TeamId = teamId },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Updates team name and description (team Admin only).</summary>
    [HttpPut("{teamId:guid}")]
    public async Task<IActionResult> Update(Guid teamId, [FromBody] UpdateTeamCommand command)
    {
        command.TeamId = teamId;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Deletes a team and its tasks/memberships (team Admin only).</summary>
    [HttpDelete("{teamId:guid}")]
    public async Task<IActionResult> Delete(Guid teamId)
    {
        var result = await _commandDispatcher.DispatchAsync(new DeleteTeamCommand { TeamId = teamId },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Overview dashboard scoped to a single team.</summary>
    [HttpGet("{teamId:guid}/dashboard")]
    public async Task<IActionResult> GetDashboard(Guid teamId)
    {
        var result = await _queryDispatcher.DispatchAsync(new GetTeamDashboardQuery { TeamId = teamId },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Lists team members (any member of the team).</summary>
    [HttpGet("{teamId:guid}/members")]
    public async Task<IActionResult> GetMembers(Guid teamId, [FromQuery] bool? activeOnly = null)
    {
        var result = await _queryDispatcher.DispatchAsync(
            new GetTeamMembersQuery { TeamId = teamId, ActiveOnly = activeOnly },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Adds an existing registered user to the team by email (team Admin only).</summary>
    [HttpPost("{teamId:guid}/members")]
    public async Task<IActionResult> AddMember(Guid teamId, [FromBody] AddTeamMemberCommand command)
    {
        command.TeamId = teamId;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Updates a team member's role (team Admin only; 409 if demoting the last active Admin).</summary>
    [HttpPut("{teamId:guid}/members/{userId:guid}/role")]
    public async Task<IActionResult> UpdateMemberRole(Guid teamId, Guid userId,
        [FromBody] UpdateTeamMemberRoleCommand command)
    {
        command.TeamId = teamId;
        command.UserId = userId;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Removes a member (team Admin) or leaves the team (self). 409 for the last active Admin.</summary>
    [HttpDelete("{teamId:guid}/members/{userId:guid}")]
    public async Task<IActionResult> RemoveMember(Guid teamId, Guid userId)
    {
        var result = await _commandDispatcher.DispatchAsync(
            new RemoveTeamMemberCommand { TeamId = teamId, UserId = userId },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }
}
