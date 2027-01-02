using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskFlow.API.Common;
using TaskFlow.Application.Commands.Tasks;
using TaskFlow.Application.Commands.Tasks.UpdateTaskCommand;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.API.Controllers;

[Authorize]
[ApiController]
[Route("api")]
public class TasksController : ControllerBase
{
    private readonly ICommandDispatcher _commandDispatcher;
    private readonly IQueryDispatcher _queryDispatcher;
    private readonly ICurrentUserService _currentUserService;
    private readonly IRealTimeNotifier _realTimeNotifier;
    private readonly IUnitOfWork _unitOfWork;

    public TasksController(
        ICommandDispatcher commandDispatcher,
        IQueryDispatcher queryDispatcher,
        ICurrentUserService currentUserService,
        IRealTimeNotifier realTimeNotifier,
        IUnitOfWork unitOfWork)
    {
        _commandDispatcher = commandDispatcher;
        _queryDispatcher = queryDispatcher;
        _currentUserService = currentUserService;
        _realTimeNotifier = realTimeNotifier;
        _unitOfWork = unitOfWork;
    }

    /// <summary>Lists tasks inside a team, newest first (sort=createdAt) or in board order (sort=position).</summary>
    [HttpGet("teams/{teamId:guid}/tasks")]
    public async Task<IActionResult> GetAll(Guid teamId, [FromQuery] GetTasksQuery query)
    {
        query.TeamId = teamId;
        var result = await _queryDispatcher.DispatchAsync(query, HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Creates a task inside a team. Team Manager or Admin only (403 for Members or non-members).</summary>
    [HttpPost("teams/{teamId:guid}/tasks")]
    public async Task<IActionResult> Create(Guid teamId, [FromBody] CreateTaskCommand command)
    {
        if (_currentUserService.UserId is not { } userId)
            return this.Problem(ErrorType.Unauthorized, "The access token does not identify a user.");

        command.TeamId = teamId;
        command.CreatedById = userId;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        if (result.IsSuccess && result.Data is not null)
            await NotifyTaskBoardChangedAsync(result.Data.TeamId, result.Data.Id, result.Data.CreatedById,
                result.Data.AssignedToId, "created");
        return this.ToActionResult(result);
    }

    [HttpGet("tasks/{id:guid}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var result = await _queryDispatcher.DispatchAsync(new GetTaskByIdQuery { TaskId = id },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Chronological activity history for a task (status transitions, attachments, assignments, edits).</summary>
    [HttpGet("tasks/{id:guid}/history")]
    public async Task<IActionResult> GetHistory(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var result = await _queryDispatcher.DispatchAsync(
            new GetTaskHistoryQuery { TaskId = id, Page = page, PageSize = pageSize },
            HttpContext.RequestAborted);
        return this.ToActionResult(result);
    }

    /// <summary>Replaces title, description, priority, due date, assignee and status.</summary>
    [HttpPut("tasks/{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateTaskCommand command)
    {
        command.TaskId = id;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        if (result.IsSuccess && result.Data is not null)
            await NotifyTaskBoardChangedAsync(result.Data.TeamId, result.Data.Id, result.Data.CreatedById,
                result.Data.AssignedToId, "updated");
        return this.ToActionResult(result);
    }

    /// <summary>Body <c>{ "status": "InProgress" }</c>. Creator, assignee, team Manager or team Admin.</summary>
    [HttpPatch("tasks/{id:guid}/status")]
    public async Task<IActionResult> ChangeStatus(Guid id, [FromBody] ChangeTaskStatusCommand command)
    {
        command.TaskId = id;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        if (result.IsSuccess && result.Data is not null)
            await NotifyTaskBoardChangedAsync(result.Data.TeamId, result.Data.Id, result.Data.CreatedById,
                result.Data.AssignedToId, "moved");
        return this.ToActionResult(result);
    }

    /// <summary>Body <c>{ "assignedToId": "&lt;guid&gt;" }</c>, or <c>null</c> to unassign.</summary>
    [HttpPatch("tasks/{id:guid}/assignee")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignTaskCommand command)
    {
        command.TaskId = id;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        if (result.IsSuccess && result.Data is not null)
            await NotifyTaskBoardChangedAsync(result.Data.TeamId, result.Data.Id, result.Data.CreatedById,
                result.Data.AssignedToId, "updated");
        return this.ToActionResult(result);
    }

    /// <summary>Moves a task inside its team's board column.</summary>
    [HttpPatch("tasks/{id:guid}/move")]
    public async Task<IActionResult> Move(Guid id, [FromBody] MoveTaskCommand command)
    {
        command.TaskId = id;
        var result = await _commandDispatcher.DispatchAsync(command, HttpContext.RequestAborted);
        if (result.IsSuccess && result.Data is not null)
            await NotifyTaskBoardChangedAsync(result.Data.TeamId, result.Data.Id, result.Data.CreatedById,
                result.Data.AssignedToId, "moved");
        return this.ToActionResult(result);
    }

    /// <summary>Creator or team Admin. Comments are deleted with the task; notifications stay, without the task link.</summary>
    [HttpDelete("tasks/{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var result = await _commandDispatcher.DispatchAsync(new DeleteTaskCommand { TaskId = id },
            HttpContext.RequestAborted);
        if (!result.IsSuccess)
            return this.ToActionResult(Result<bool>.Failure(result.ErrorMessage ?? "Request failed", result.ErrorType));

        if (result.Data is { } deleted)
            await NotifyTaskBoardChangedAsync(deleted.TeamId, deleted.TaskId, deleted.CreatedById,
                deleted.AssignedToId, "deleted");

        return this.ToActionResult(Result<bool>.Success(true));
    }

    private async Task NotifyTaskBoardChangedAsync(Guid teamId, Guid taskId, Guid creatorId, Guid? assigneeId,
        string action)
    {
        var recipients = await _unitOfWork.GetTeamBoardRecipientIdsAsync(teamId, creatorId, assigneeId,
            HttpContext.RequestAborted);
        await _realTimeNotifier.NotifyBoardChangedAsync(
            new BoardChangeDto(teamId, taskId, action, _currentUserService.UserId), recipients);
    }
}
