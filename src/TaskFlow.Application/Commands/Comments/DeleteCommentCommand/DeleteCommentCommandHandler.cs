using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Comments;

/// <summary>The author or a team Admin (moderation) may delete a comment.</summary>
public class DeleteCommentCommandHandler : ICommandHandler<DeleteCommentCommand, Result<bool>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public DeleteCommentCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<bool>> HandleAsync(DeleteCommentCommand command, CancellationToken cancellationToken)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<bool>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var comment = await _unitOfWork.Comments.GetByIdAsync(command.CommentId, cancellationToken);
        if (comment == null)
            return Result<bool>.NotFound("Comment not found");

        var teamId = (await _unitOfWork.TasksItems.ListAsync(
            t => t.Id == comment.TaskId, t => t.TeamId, cancellationToken)).SingleOrDefault();
        var access = await _unitOfWork.GetTeamAccessAsync(teamId, actorId, cancellationToken);
        if (access is null)
            return Result<bool>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<bool>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!comment.CanBeDeletedBy(actorId, access.Value.Role))
            return Result<bool>.Forbidden("Only the author or a team Admin can delete this comment.");

        await _unitOfWork.Comments.DeleteAsync(comment, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<bool>.Success(true);
    }
}
