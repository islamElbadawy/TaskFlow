using System;
using System.Collections.Generic;
using System.Text;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Users.auth;

public class ChangePasswordCommandHandler : ICommandHandler<ChangePassowrdCommand, Result<bool>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordService _passwordService;
    private readonly IUserAuthCache _authCache;

    public ChangePasswordCommandHandler(
        IUnitOfWork unitOfWork,
        IPasswordService passwordService,
        IUserAuthCache authCache)
    {
        _unitOfWork = unitOfWork;
        _passwordService = passwordService;
        _authCache = authCache;
    }
    public async Task<Result<bool>> HandleAsync(ChangePassowrdCommand command, CancellationToken cancellationToken)
    {
        var user = await _unitOfWork.Users.GetByIdAsync(command.UserId, cancellationToken);
        if (user == null)
            return Result<bool>.NotFound("User not found.");

        if (string.IsNullOrEmpty(user.PasswordHash))
            return Result<bool>.Validation("Password login is not enabled for this account.");

        if (!_passwordService.VerifyPassword(command.CurrentPassword, user.PasswordHash))
            return Result<bool>.Validation("Current password is incorrect.");

        user.PasswordHash = _passwordService.HashPassword(command.NewPassword);
        // Signs out every session, including a stolen token and the caller's own: everyone logs in with the new password.
        user.RevokeTokens();

        await _unitOfWork.Users.UpdateAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _authCache.Invalidate(user.Id);

        return Result<bool>.Success(true);
    }
}
