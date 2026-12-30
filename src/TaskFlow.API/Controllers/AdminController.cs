using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Commands.Admin;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Queries.Admin;

namespace TaskFlow.API.Controllers;

/// <summary>
/// Privacy-preserving Super Admin control plane: team metadata and suspension lockouts plus system broadcast
/// announcements. Never exposes team task titles, descriptions, comments, or member identities.
/// </summary>
[Authorize]
[ApiController]
[Route("api/admin")]
public class AdminController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly IQueryDispatcher _queryDispatcher;

    public AdminController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
    }

    [HttpGet("teams")]
    public async Task<IActionResult> GetTeams([FromQuery] GetAdminTeamsQuery query)
    {
        var result = await _queryDispatcher.DispatchAsync(query, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpPatch("teams/{teamId:guid}/suspend")]
    public async Task<IActionResult> SetTeamSuspended(Guid teamId, [FromBody] SetTeamSuspendedCommand command)
    {
        command.TeamId = teamId;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpGet("announcements")]
    public async Task<IActionResult> GetAnnouncements()
    {
        var result = await _queryDispatcher.DispatchAsync(new GetAnnouncementsQuery(), HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpPost("announcements")]
    public async Task<IActionResult> BroadcastAnnouncement([FromBody] BroadcastAnnouncementCommand command)
    {
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }
}
