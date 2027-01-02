using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

public class CreateTaskCommandHandler : ICommandHandler<CreateTaskCommand, Result<TaskDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly TaskNotifications _taskNotifications;

    public CreateTaskCommandHandler(IUnitOfWork unitOfWork, TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<TaskDto>> HandleAsync(CreateTaskCommand command, CancellationToken cancellationToken)
    {
        var team = (await _unitOfWork.Teams.ListAsync(
            t => t.Id == command.TeamId, t => new { t.Id, t.Name }, cancellationToken)).SingleOrDefault();
        if (team is null)
            return Result<TaskDto>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(command.TeamId, command.CreatedById, cancellationToken);
        if (access is null)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (access.Value.Role is not (TeamRole.Admin or TeamRole.Manager))
            return Result<TaskDto>.Forbidden("Only team Managers and Admins can create tasks.");

        var createdBy = await _unitOfWork.Users.GetByIdAsync(command.CreatedById, cancellationToken);
        if (createdBy == null)
            return Result<TaskDto>.NotFound("Creator user not found");

        User? assignedTo = null;
        if (command.AssignedToId.HasValue)
        {
            var assigneeError = await _unitOfWork.CheckAssigneeAsync(command.TeamId, command.AssignedToId.Value,
                cancellationToken);
            if (assigneeError != null)
                return Result<TaskDto>.Validation(assigneeError);

            assignedTo = await _unitOfWork.Users.GetByIdAsync(command.AssignedToId.Value, cancellationToken);
        }

        if (!Enum.TryParse<TaskPriority>(command.Priority, true, out var priority) || !Enum.IsDefined(priority))
            return Result<TaskDto>.Validation("Priority must be one of: Low, Medium, High");

        var taskItem = new TaskItem
        {
            TeamId = command.TeamId,
            Title = command.Title,
            Description = command.Description,
            Priority = priority,
            Status = TaskItemStatus.Todo,
            Position = await _unitOfWork.TasksItems.NextPositionAsync(command.TeamId, TaskItemStatus.Todo, cancellationToken),
            DueDate = command.DueDate,
            CreatedByUserId = command.CreatedById,
            AssignedToUserId = command.AssignedToId
        };

        await _unitOfWork.TasksItems.AddAsync(taskItem, cancellationToken);
        await _unitOfWork.TaskActivities.AddAsync(TaskActivity.Create(
            taskItem.Id,
            command.CreatedById,
            $"{createdBy.FirstName} {createdBy.LastName}".Trim(),
            TaskActivityActions.TaskCreated,
            toValue: taskItem.Status.ToString()), cancellationToken);
        await _taskNotifications.TaskAssignedAsync(command.CreatedById, command.TeamId, taskItem.Id, taskItem.Title,
            taskItem.AssignedToUserId, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var taskDto = new TaskDto(
            Id: taskItem.Id,
            TeamId: team.Id,
            TeamName: team.Name,
            Title: taskItem.Title,
            Description: taskItem.Description,
            Status: taskItem.Status.ToString(),
            Position: taskItem.Position,
            Priority: taskItem.Priority.ToString(),
            DueDate: taskItem.DueDate,
            CreatedById: taskItem.CreatedByUserId,
            CreatedByName: $"{createdBy.FirstName} {createdBy.LastName}",
            AssignedToId: taskItem.AssignedToUserId,
            AssignedToName: assignedTo != null ? $"{assignedTo.FirstName} {assignedTo.LastName}" : null,
            CreatedAt: taskItem.CreatedAt,
            UpdatedAt: taskItem.UpdatedAt,
            CommentsCount: 0,
            AssignedToAvatarUrl: TaskFlow.Application.Common.Media.MediaUrls.Avatar(assignedTo?.AvatarMediaId),
            CreatedByAvatarUrl: TaskFlow.Application.Common.Media.MediaUrls.Avatar(createdBy.AvatarMediaId)
        );

        return Result<TaskDto>.Success(taskDto);
    }
}
