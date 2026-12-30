using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Queries.Tasks;

public class GetTaskByIdQueryHandler : IQueryHandler<GetTaskByIdQuery, Result<TaskDto>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public GetTaskByIdQueryHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<TaskDto>> HandleAsync(GetTaskByIdQuery query,
        CancellationToken cancellationToken = default)
    {
        if (!_currentUserService.TryGetUserId(out var actorId))
            return Result<TaskDto>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var task = await _unitOfWork.TasksItems.GetDtoAsync(query.TaskId, cancellationToken);
        if (task is null)
            return Result<TaskDto>.NotFound("Task not found");

        var access = await _unitOfWork.GetTeamAccessAsync(task.TeamId, actorId, cancellationToken);
        if (access is null)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.NotTeamMemberMessage);
        if (access.Value.IsSuspended)
            return Result<TaskDto>.Forbidden(TeamAccessExtensions.SuspendedMessage(access.Value.SuspensionReason));

        if (access.Value.Role is not (TeamRole.Admin or TeamRole.Manager) &&
            task.CreatedById != actorId && task.AssignedToId != actorId)
            return Result<TaskDto>.Forbidden("You do not have access to this task.");

        return Result<TaskDto>.Success(task);
    }
}
