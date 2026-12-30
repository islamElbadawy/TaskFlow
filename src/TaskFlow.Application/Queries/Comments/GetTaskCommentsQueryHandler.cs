using System.Linq.Expressions;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Pagination;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Comments;

public class GetTaskCommentsQueryHandler : IQueryHandler<GetTaskCommentsQuery, Result<PaginatedList<CommentDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTaskCommentsQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<PaginatedList<CommentDto>>> HandleAsync(GetTaskCommentsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<PaginatedList<CommentDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var taskId = query.TaskId;
        var task = (await _unitOfWork.TasksItems.ListAsync(
            t => t.Id == taskId,
            t => new { t.TeamId, t.CreatedByUserId, t.AssignedToUserId },
            cancellationToken)).SingleOrDefault();
        if (task is null)
            return Result<PaginatedList<CommentDto>>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<PaginatedList<CommentDto>>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<PaginatedList<CommentDto>>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (access.Value.Role is not (TeamRole.Admin or TeamRole.Manager) &&
            task.CreatedByUserId != actorId && task.AssignedToUserId != actorId)
            return Result<PaginatedList<CommentDto>>.Forbidden("You do not have access to this task's comments.");

        Expression<Func<Comment, bool>> filter = c => c.TaskId == taskId;

        var totalCount = await _unitOfWork.Comments.CountAsync(filter, cancellationToken);

        var items = await _unitOfWork.Comments.ListAsync(
            filter,
            orderBy: c => c.CreatedAt,
            descending: false,
            skip: (query.Page - 1) * query.PageSize,
            take: query.PageSize,
            selector: CommentProjections.ToDto,
            cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);
        return Result<PaginatedList<CommentDto>>.Success(
            new PaginatedList<CommentDto>(items.ToList(), query.Page, query.PageSize, totalCount, totalPages));
    }
}
