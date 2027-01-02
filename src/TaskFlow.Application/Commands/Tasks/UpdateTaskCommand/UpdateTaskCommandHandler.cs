using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks.UpdateTaskCommand;

/// <summary>PUT /api/tasks/{id}: replaces every editable field. Creator, team Manager or team Admin only.</summary>
public class UpdateTaskCommandHandler : ICommandHandler<UpdateTaskCommand, Result<TaskDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public UpdateTaskCommandHandler(
        IUnitOfWork unitOfWork,
        ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TaskDto>> HandleAsync(UpdateTaskCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TaskDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        if (!Enum.TryParse<TaskItemStatus>(command.Status, true, out var status) || !Enum.IsDefined(status))
            return Result<TaskDto>.Validation("Status must be one of: Todo, InProgress, Done");

        if (!Enum.TryParse<TaskPriority>(command.Priority, true, out var priority) || !Enum.IsDefined(priority))
            return Result<TaskDto>.Validation("Priority must be one of: Low, Medium, High");

        var task = await _unitOfWork.TasksItems.GetByIdAsync(command.TaskId, cancellationToken);
        if (task == null)
            return Result<TaskDto>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanBeEditedBy(actorId, access.Value.Role))
            return Result<TaskDto>.Forbidden("Only the task's creator, a team Manager or a team Admin can edit this task.");

        if (command.AssignedToId is { } assigneeId && assigneeId != task.AssignedToUserId)
        {
            var assigneeError = await _unitOfWork.CheckAssigneeAsync(task.TeamId, assigneeId, cancellationToken);
            if (assigneeError != null)
                return Result<TaskDto>.Validation(assigneeError);
        }

        var before = (task.Title, task.Description, task.Priority, task.DueDate, task.Status, task.AssignedToUserId);

        task.UpdateDetails(command.Title, command.Description, priority, command.DueDate);
        if (status != task.Status)
            task.MoveTo(status, await _unitOfWork.TasksItems.NextPositionAsync(task.TeamId, status, cancellationToken));
        task.AssignTo(command.AssignedToId);

        var changed = (task.Title, task.Description, task.Priority, task.DueDate, task.Status, task.AssignedToUserId) != before;
        if (changed)
        {
            var userIds = new List<Guid> { actorId };
            if (task.AssignedToUserId != before.AssignedToUserId)
            {
                if (before.AssignedToUserId is { } prevId) userIds.Add(prevId);
                if (task.AssignedToUserId is { } nextId) userIds.Add(nextId);
            }
            var distinctIds = userIds.Distinct().ToList();
            var userNames = (await _unitOfWork.Users.ListAsync(
                u => distinctIds.Contains(u.Id),
                u => new { u.Id, Name = u.FirstName + " " + u.LastName },
                cancellationToken)).ToDictionary(u => u.Id, u => u.Name);
            var actorName = userNames.GetValueOrDefault(actorId, "Unknown");

            if (task.Status != before.Status)
            {
                await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                    task.Id, actorId, actorName, TaskActivityActions.StatusChanged,
                    fromValue: before.Status.ToString(), toValue: task.Status.ToString()), cancellationToken);
            }
            if (task.AssignedToUserId != before.AssignedToUserId)
            {
                await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                    task.Id, actorId, actorName, TaskActivityActions.AssigneeChanged,
                    fromValue: before.AssignedToUserId is { } p ? userNames.GetValueOrDefault(p) : null,
                    toValue: task.AssignedToUserId is { } n ? userNames.GetValueOrDefault(n) : null), cancellationToken);
            }
            if (task.Priority != before.Priority)
            {
                await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                    task.Id, actorId, actorName, TaskActivityActions.PriorityChanged,
                    fromValue: before.Priority.ToString(), toValue: task.Priority.ToString()), cancellationToken);
            }
            if (task.DueDate != before.DueDate)
            {
                await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                    task.Id, actorId, actorName, TaskActivityActions.DueDateChanged,
                    fromValue: before.DueDate?.ToString("O"), toValue: task.DueDate?.ToString("O")), cancellationToken);
            }
            if (task.Title != before.Title || task.Description != before.Description)
            {
                await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                    task.Id, actorId, actorName, TaskActivityActions.TaskUpdated), cancellationToken);
            }
        }

        if (task.AssignedToUserId != before.AssignedToUserId)
            await _taskNotifications.TaskAssignedAsync(actorId, task.TeamId, task.Id, task.Title, task.AssignedToUserId, cancellationToken);
        if (task.Status == TaskItemStatus.Done && before.Status != TaskItemStatus.Done)
            await _taskNotifications.TaskCompletedAsync(actorId, task.TeamId, task.Id, task.Title, task.CreatedByUserId, cancellationToken);
        if (changed)
            await _taskNotifications.TaskUpdatedAsync(actorId, task.TeamId, task.Id, task.Title, task.AssignedToUserId, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var taskDto = await _unitOfWork.TasksItems.GetDtoAsync(task.Id, cancellationToken);
        return Result<TaskDto>.Success(taskDto!);
    }
}
