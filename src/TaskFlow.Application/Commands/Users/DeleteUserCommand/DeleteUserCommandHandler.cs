using TaskFlow.Application.Common;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Users.DeleteUserCommand;

public class DeleteUserCommandHandler : ICommandHandler<DeleteUserCommand, Result<bool>>
{
    public const string LastActiveTeamAdminMessage =
        "Cannot delete account while you are the last active Admin of a team";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IUserAuthCache _authCache;

    public DeleteUserCommandHandler(IUnitOfWork unitOfWork, IUserAuthCache authCache)
    {
        _unitOfWork = unitOfWork;
        _authCache = authCache;
    }

    public async Task<Result<bool>> HandleAsync(DeleteUserCommand command, CancellationToken cancellationToken)
    {
        var user = await _unitOfWork.Users.GetByIdAsync(command.UserId, cancellationToken);
        if (user == null)
            return Result<bool>.NotFound("User not found");

        var adminTeamIds = await _unitOfWork.TeamMembers.ListAsync(
            m => m.UserId == command.UserId && m.Role == TeamRole.Admin,
            m => m.TeamId,
            cancellationToken);

        foreach (var teamId in adminTeamIds)
        {
            if (await _unitOfWork.IsLastActiveTeamAdminAsync(teamId, command.UserId, cancellationToken))
                return Result<bool>.Conflict(LastActiveTeamAdminMessage);
        }

        var hasCreatedTasks = await _unitOfWork.TasksItems
            .AnyAsync(t => t.CreatedByUserId == command.UserId, cancellationToken);
        if (hasCreatedTasks)
            return Result<bool>.Conflict("Cannot delete user with created tasks");

        var hasComments = await _unitOfWork.Comments
            .AnyAsync(c => c.UserId == command.UserId, cancellationToken);
        if (hasComments)
            return Result<bool>.Conflict("Cannot delete user with comments");

        await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
            user.Id,
            user.FullName,
            user.Email,
            AuditActions.UserDeletedSelf,
            AuditTargetTypes.User,
            user.Id,
            $"{user.FullName} ({user.Email})"), cancellationToken);

        await _unitOfWork.Users.DeleteAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _authCache.Invalidate(user.Id);

        return Result<bool>.Success(true);
    }
}
