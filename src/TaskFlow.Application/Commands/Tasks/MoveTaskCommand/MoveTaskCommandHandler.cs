using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>
/// Moves a task to a place in a status column inside its team (drag and drop on the board).
/// Same permission as a status change: creator, assignee, team Manager or team Admin.
/// </summary>
public class MoveTaskCommandHandler : ICommandHandler<MoveTaskCommand, Result<TaskDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public MoveTaskCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TaskDto>> HandleAsync(MoveTaskCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TaskDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!Enum.TryParse<TaskItemStatus>(command.Status, true, out var status) || !Enum.IsDefined(status))
            return Result<TaskDto>.Validation("Status must be one of: Todo, InProgress, Done");

        var task = await _unitOfWork.TasksItems.GetByIdAsync(command.TaskId, cancellationToken);
        if (task == null)
            return Result<TaskDto>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanChangeStatusBy(actorId, access.Value.Role))
            return Result<TaskDto>.Forbidden(
                "Only the task's creator, its assignee, a team Manager or a team Admin can move this task.");

        var previousStatus = task.Status;

        // Strictly scoped to task.TeamId so column ordering never leaks across teams.
        var others = (await _unitOfWork.TasksItems.FindAsync(
            t => t.TeamId == task.TeamId && t.Id != task.Id && (t.Status == status || t.Status == previousStatus),
            cancellationToken)).ToList();

        var target = others.Where(t => t.Status == status).InBoardOrder();
        var index = target.Count;
        if (command.BeforeTaskId is { } beforeId)
        {
            index = target.FindIndex(t => t.Id == beforeId);
            if (index < 0)
                return Result<TaskDto>.Validation($"beforeTaskId must be a task in the {status} column");
        }

        target.Insert(index, task);
        task.MoveTo(status, index);
        target.Renumber();

        if (status != previousStatus)
        {
            others.Where(t => t.Status == previousStatus).InBoardOrder().Renumber();

            var actorName = (await _unitOfWork.Users.ListAsync(
                u => u.Id == actorId, u => u.FirstName + " " + u.LastName, cancellationToken)).SingleOrDefault() ?? "Unknown";
            await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                task.Id,
                actorId,
                actorName,
                TaskActivityActions.StatusChanged,
                fromValue: previousStatus.ToString(),
                toValue: status.ToString()), cancellationToken);

            await _taskNotifications.StatusChangedAsync(actorId, task, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var taskDto = await _unitOfWork.TasksItems.GetDtoAsync(task.Id, cancellationToken);
        return Result<TaskDto>.Success(taskDto!);
    }
}
