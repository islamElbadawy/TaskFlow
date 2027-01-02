using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Pagination;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Tasks;

public class GetTaskHistoryQueryHandler : IQueryHandler<GetTaskHistoryQuery, Result<PaginatedList<TaskActivityDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTaskHistoryQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<PaginatedList<TaskActivityDto>>> HandleAsync(GetTaskHistoryQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<PaginatedList<TaskActivityDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var task = await _unitOfWork.TasksItems.GetByIdAsync(query.TaskId, cancellationToken);
        if (task is null)
            return Result<PaginatedList<TaskActivityDto>>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<PaginatedList<TaskActivityDto>>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<PaginatedList<TaskActivityDto>>.Forbidden(
                TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (!task.CanBeViewedBy(actorId, access.Value.Role))
            return Result<PaginatedList<TaskActivityDto>>.Forbidden("You do not have permission to view this task.");

        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var totalCount = await _unitOfWork.TaskActivities.CountAsync(
            a => a.TaskId == query.TaskId, cancellationToken);

        var items = await _unitOfWork.TaskActivities.ListAsync(
            a => a.TaskId == query.TaskId,
            orderBy: q => q.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id),
            skip: (page - 1) * pageSize,
            take: pageSize,
            selector: a => new TaskActivityDto(
                a.Id,
                a.TaskId,
                a.ActorUserId,
                a.ActorName,
                a.Actor != null && a.Actor.AvatarMediaId != null
                    ? "/api/media/avatars/" + a.Actor.AvatarMediaId.Value.ToString()
                    : null,
                a.Action,
                a.FromValue,
                a.ToValue,
                a.CreatedAt),
            cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Result<PaginatedList<TaskActivityDto>>.Success(
            new PaginatedList<TaskActivityDto>(items.ToList(), page, pageSize, totalCount, totalPages));
    }
}
