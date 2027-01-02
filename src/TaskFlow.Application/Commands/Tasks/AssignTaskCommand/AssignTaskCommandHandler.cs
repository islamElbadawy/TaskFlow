using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.Queries.Tasks;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>Creator, team Manager or team Admin may (re)assign or unassign a task.</summary>
public class AssignTaskCommandHandler : ICommandHandler<AssignTaskCommand, Result<TaskDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public AssignTaskCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TaskDto>> HandleAsync(AssignTaskCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TaskDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var task = await _unitOfWork.TasksItems.GetByIdAsync(command.TaskId, cancellationToken);
        if (task == null)
            return Result<TaskDto>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanBeEditedBy(actorId, access.Value.Role))
            return Result<TaskDto>.Forbidden("Only the task's creator, a team Manager or a team Admin can assign this task.");

        if (command.AssignedToId is { } assigneeId && assigneeId != task.AssignedToUserId)
        {
            var assigneeError = await _unitOfWork.CheckAssigneeAsync(task.TeamId, assigneeId, cancellationToken);
            if (assigneeError != null)
                return Result<TaskDto>.Validation(assigneeError);
        }

        var previousAssigneeId = task.AssignedToUserId;
        task.AssignTo(command.AssignedToId);

        if (task.AssignedToUserId != previousAssigneeId)
        {
            var userIds = new List<Guid> { actorId };
            if (previousAssigneeId is { } prevId) userIds.Add(prevId);
            if (task.AssignedToUserId is { } nextId) userIds.Add(nextId);
            var distinctIds = userIds.Distinct().ToList();

            var userNames = (await _unitOfWork.Users.ListAsync(
                u => distinctIds.Contains(u.Id),
                u => new { u.Id, Name = u.FirstName + " " + u.LastName },
                cancellationToken)).ToDictionary(u => u.Id, u => u.Name);

            await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
                task.Id,
                actorId,
                userNames.GetValueOrDefault(actorId, "Unknown"),
                TaskActivityActions.AssigneeChanged,
                fromValue: previousAssigneeId is { } p ? userNames.GetValueOrDefault(p) : null,
                toValue: task.AssignedToUserId is { } n ? userNames.GetValueOrDefault(n) : null),
                cancellationToken);

            await _taskNotifications.TaskAssignedAsync(actorId, task.TeamId, task.Id, task.Title, task.AssignedToUserId, cancellationToken);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var taskDto = await _unitOfWork.TasksItems.GetDtoAsync(task.Id, cancellationToken);
        return Result<TaskDto>.Success(taskDto!);
    }
}
