using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Users.PasswordReset;

public class ResetPasswordCommandHandler : ICommandHandler<ResetPasswordCommand, Result<bool>>
{
    public const string InvalidOrExpiredMessage = "This password reset link is invalid or has expired.";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IPasswordService _passwordService;
    private readonly IUserAuthCache _authCache;

    public ResetPasswordCommandHandler(
        IUnitOfWork unitOfWork,
        IPasswordService passwordService,
        IUserAuthCache authCache)
    {
        _unitOfWork = unitOfWork;
        _passwordService = passwordService;
        _authCache = authCache;
    }

    public async Task<Result<bool>> HandleAsync(ResetPasswordCommand command, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var tokenHash = ForgotPasswordCommandHandler.HashToken(command.Token.Trim());

        var token = await _unitOfWork.PasswordResetTokens.FirstOrDefaultAsync(
            t => t.TokenHash == tokenHash, cancellationToken);
        if (token is null || !token.IsUsable(now))
            return Result<bool>.Validation(InvalidOrExpiredMessage);

        var user = await _unitOfWork.Users.GetByIdAsync(token.UserId, cancellationToken);
        if (user is null || !user.IsActive)
            return Result<bool>.Validation(InvalidOrExpiredMessage);

        user.PasswordHash = _passwordService.HashPassword(command.NewPassword);
        user.RevokeTokens();

        token.MarkUsed(now);

        var otherTokens = await _unitOfWork.PasswordResetTokens.FindAsync(
            t => t.UserId == user.Id && t.Id != token.Id && t.UsedAt == null, cancellationToken);
        foreach (var other in otherTokens)
            other.MarkUsed(now);

        await _unitOfWork.Users.UpdateAsync(user, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        _authCache.Invalidate(user.Id);

        return Result<bool>.Success(true);
    }
}
