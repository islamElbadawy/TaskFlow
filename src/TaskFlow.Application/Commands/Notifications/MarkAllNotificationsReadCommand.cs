using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Notifications;

/// <summary>POST /api/notifications/read-all. Returns how many notifications were marked as read.</summary>
public class MarkAllNotificationsReadCommand : ICommand<Result<int>>
{
}

public class MarkAllNotificationsReadCommandHandler : ICommandHandler<MarkAllNotificationsReadCommand, Result<int>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ICurrentUserService _currentUserService;

    public MarkAllNotificationsReadCommandHandler(IUnitOfWork unitOfWork, ICurrentUserService currentUserService)
    {
        _unitOfWork = unitOfWork;
        _currentUserService = currentUserService;
    }

    public async Task<Result<int>> HandleAsync(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        if (_currentUserService.UserId is not { } userId)
            return Result<int>.Unauthorized(CurrentUserExtensions.NoActorMessage);

        var updated = await _unitOfWork.MarkAllNotificationsReadAsync(userId, cancellationToken);
        return Result<int>.Success(updated);
    }
}
