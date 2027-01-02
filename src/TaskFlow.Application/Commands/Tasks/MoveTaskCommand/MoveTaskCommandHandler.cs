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

        // Project only lightweight ordering columns for the target column; normal drags update a single row.
        var target = (await _unitOfWork.TasksItems.ListAsync(
                t => t.TeamId == task.TeamId && t.Status == status && t.Id != task.Id,
                t => new { t.Id, t.Position, t.CreatedAt },
                cancellationToken))
            .OrderBy(t => t.Position)
            .ThenBy(t => t.CreatedAt)
            .ThenBy(t => t.Id)
            .ToList();

        var index = target.Count;
        if (command.BeforeTaskId is { } beforeId)
        {
            index = target.FindIndex(t => t.Id == beforeId);
            if (index < 0)
                return Result<TaskDto>.Validation($"beforeTaskId must be a task in the {status} column");
        }

        int? computedPosition = null;
        if (target.Count == 0)
        {
            computedPosition = 0;
        }
        else if (index == target.Count)
        {
            var next = (long)target[^1].Position + TaskPositions.PositionStep;
            if (next <= int.MaxValue)
                computedPosition = (int)next;
        }
        else if (index == 0)
        {
            var prev = (long)target[0].Position - TaskPositions.PositionStep;
            if (prev >= int.MinValue)
                computedPosition = (int)prev;
        }
        else
        {
            var prev = (long)target[index - 1].Position;
            var next = (long)target[index].Position;
            if (next - prev > 1)
                computedPosition = (int)(prev + (next - prev) / 2);
        }

        if (computedPosition is { } pos)
        {
            task.MoveTo(status, pos);
        }
        else
        {
            // Adjacent gap exhausted or int range hit: rebalance only the target column with sparse gaps.
            var targetEntities = (await _unitOfWork.TasksItems.FindAsync(
                t => t.TeamId == task.TeamId && t.Status == status && t.Id != task.Id,
                cancellationToken)).InBoardOrder();

            var insertIndex = targetEntities.Count;
            if (command.BeforeTaskId is { } beforeEntityId)
            {
                insertIndex = targetEntities.FindIndex(t => t.Id == beforeEntityId);
                if (insertIndex < 0)
                    return Result<TaskDto>.Validation($"beforeTaskId must be a task in the {status} column");
            }

            targetEntities.Insert(insertIndex, task);
            task.MoveTo(status, insertIndex);
            targetEntities.RenumberSparse();
        }

        if (status != previousStatus)
        {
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
