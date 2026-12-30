using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>Creator or team Admin may delete a task. Its comments are deleted by the database (cascade) and its
/// notifications keep existing with the task link cleared (SET NULL).</summary>
public class DeleteTaskCommandHandler : ICommandHandler<DeleteTaskCommand, Result<DeletedTaskInfo>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public DeleteTaskCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<DeletedTaskInfo>> HandleAsync(DeleteTaskCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<DeletedTaskInfo>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var task = await _unitOfWork.TasksItems.GetByIdAsync(command.TaskId, cancellationToken);
        if (task == null)
            return Result<DeletedTaskInfo>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<DeletedTaskInfo>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<DeletedTaskInfo>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanBeDeletedBy(actorId, access.Value.Role))
            return Result<DeletedTaskInfo>.Forbidden("Only the task's creator or a team Admin can delete this task.");

        var info = new DeletedTaskInfo(task.TeamId, task.Id, task.CreatedByUserId, task.AssignedToUserId);

        await _unitOfWork.TasksItems.DeleteAsync(task, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<DeletedTaskInfo>.Success(info);
    }
}
