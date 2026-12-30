using System.Linq.Expressions;
using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Pagination;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Tasks;

public class GetTasksQueryHandler : IQueryHandler<GetTasksQuery, Result<PaginatedList<TaskListDto>>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTasksQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<PaginatedList<TaskListDto>>> HandleAsync(GetTasksQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<PaginatedList<TaskListDto>>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var teamExists = await _unitOfWork.Teams.AnyAsync(t => t.Id == query.TeamId, cancellationToken);
        if (!teamExists)
            return Result<PaginatedList<TaskListDto>>.NotFound(TeamAccessExtensions.TeamNotFoundMessage);

        var access = await _unitOfWork.GetTeamAccessAsync(query.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<PaginatedList<TaskListDto>>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<PaginatedList<TaskListDto>>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        var isPrivileged = access.Value.Role is TeamRole.Admin or TeamRole.Manager;
        if (!isPrivileged && (query.AssignedToId.HasValue || query.Unassigned))
            return Result<PaginatedList<TaskListDto>>.Forbidden(
                "Only team Managers and Admins can filter tasks by assignee.");

        TaskItemStatus? status = Enum.TryParse<TaskItemStatus>(query.Status, true, out var s) ? s : null;
        TaskPriority? priority = Enum.TryParse<TaskPriority>(query.Priority, true, out var p) ? p : null;
        var teamId = query.TeamId;
        var assignedToId = query.AssignedToId;
        var createdById = query.CreatedById;
        var unassigned = query.Unassigned;
        var overdue = query.Overdue;
        var dueBefore = query.DueBefore is { } rawDueBefore
            ? rawDueBefore.Kind switch
            {
                DateTimeKind.Utc => rawDueBefore,
                DateTimeKind.Local => rawDueBefore.ToUniversalTime(),
                _ => DateTime.SpecifyKind(rawDueBefore, DateTimeKind.Utc)
            }
            : (DateTime?)null;
        var search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim().ToLower();
        var now = DateTime.UtcNow;

        Expression<Func<TaskItem, bool>> filter = t =>
            t.TeamId == teamId &&
            (isPrivileged || t.CreatedByUserId == actorId || t.AssignedToUserId == actorId) &&
            (status == null || t.Status == status) &&
            (priority == null || t.Priority == priority) &&
            (assignedToId == null || t.AssignedToUserId == assignedToId) &&
            (!unassigned || t.AssignedToUserId == null) &&
            (createdById == null || t.CreatedByUserId == createdById) &&
            (!overdue || (t.DueDate != null && t.DueDate < now && t.Status != TaskItemStatus.Done)) &&
            (dueBefore == null || (t.DueDate != null && t.DueDate <= dueBefore && t.Status != TaskItemStatus.Done)) &&
            (search == null || t.Title.ToLower().Contains(search) || t.Description.ToLower().Contains(search));

        var totalCount = await _unitOfWork.TasksItems.CountAsync(filter, cancellationToken);

        var skip = (query.Page - 1) * query.PageSize;
        var items = string.Equals(query.Sort, GetTasksQuery.SortByPosition, StringComparison.OrdinalIgnoreCase)
            ? await _unitOfWork.TasksItems.ListAsync(
                filter,
                orderBy: q => q
                    .OrderBy(t => t.Status == TaskItemStatus.Todo ? 0 : t.Status == TaskItemStatus.InProgress ? 1 : 2)
                    .ThenBy(t => t.Position)
                    .ThenBy(t => t.CreatedAt)
                    .ThenBy(t => t.Id),
                skip,
                query.PageSize,
                TaskProjections.ToListDto(now),
                cancellationToken)
            : await _unitOfWork.TasksItems.ListAsync(
                filter,
                orderBy: t => t.CreatedAt,
                descending: true,
                skip,
                take: query.PageSize,
                selector: TaskProjections.ToListDto(now),
                cancellationToken);

        var totalPages = (int)Math.Ceiling(totalCount / (double)query.PageSize);
        return Result<PaginatedList<TaskListDto>>.Success(
            new PaginatedList<TaskListDto>(items.ToList(), query.Page, query.PageSize, totalCount, totalPages));
    }
}
