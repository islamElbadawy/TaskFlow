using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Commands.Users.DeleteUserCommand;
using TaskFlow.Application.Commands.Users.UpdateUserCommand;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Queries.Users;

namespace TaskFlow.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class UsersController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly IQueryDispatcher _queryDispatcher;
    private readonly ICurrentUserService _currentUserService;

    public UsersController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher,
        ICurrentUserService currentUserService)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
        _currentUserService = currentUserService;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        var result = await _queryDispatcher.DispatchAsync(new GetUserByIdQuery { UserId = userId.Value },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateUser(Guid id, [FromBody] UpdateUserCommand command)
    {
        if (_currentUserService.UserId != id)
            return this.Problem(ErrorType.Forbidden, "You can only update your own account.");

        command.UserId = id;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteUser(Guid id)
    {
        if (_currentUserService.UserId != id)
            return this.Problem(ErrorType.Forbidden, "You can only delete your own account.");

        var result = await _commandDispatcher.DispatchAsync(new DeleteUserCommand { UserId = id },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }
}
