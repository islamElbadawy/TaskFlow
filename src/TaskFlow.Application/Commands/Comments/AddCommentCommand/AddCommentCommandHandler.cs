using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.Queries.Comments;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Comments;

/// <summary>Team Managers/Admins, the task's creator, or its assignee may comment on a task.</summary>
public class AddCommentCommandHandler : ICommandHandler<AddCommentCommand, Result<CommentDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;
    private readonly TaskNotifications _taskNotifications;

    public AddCommentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService,
        TaskNotifications taskNotifications)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
        _taskNotifications = taskNotifications;
    }

    public async Task<Result<CommentDto>> HandleAsync(AddCommentCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<CommentDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var taskId = command.TaskId;
        var task = (await _unitOfWork.TasksItems.ListAsync(t => t.Id == taskId,
            t => new { t.TeamId, t.Title, t.CreatedByUserId, t.AssignedToUserId }, cancellationToken)).SingleOrDefault();
        if (task == null)
            return Result<CommentDto>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<CommentDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<CommentDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (access.Value.Role is not (TeamRole.Admin or TeamRole.Manager) &&
            task.CreatedByUserId != actorId && task.AssignedToUserId != actorId)
            return Result<CommentDto>.Forbidden(
                "Only team Managers, Admins, the task's creator, or its assignee can comment on this task.");

        var comment = new Comment { TaskId = taskId, UserId = actorId };
        comment.Edit(command.Content);

        await _unitOfWork.Comments.AddAsync(comment, cancellationToken);
        await _taskNotifications.CommentAddedAsync(actorId, task.TeamId, taskId, task.Title, task.CreatedByUserId,
            task.AssignedToUserId, cancellationToken);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await _taskNotifications.PublishAsync(cancellationToken);

        var commentDto = await _unitOfWork.Comments.GetDtoAsync(comment.Id, cancellationToken);
        return Result<CommentDto>.Success(commentDto!);
    }
}
