using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Email;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Users.PasswordReset;

public class ForgotPasswordCommandHandler : ICommandHandler<ForgotPasswordCommand, Result<bool>>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IUnitOfWork _unitOfWork;
    private readonly IOptions<AppSettings> _appSettings;
    private readonly IOptions<OutboxSettings> _outboxSettings;
    private readonly IOutboxProcessor _outboxProcessor;
    private readonly OutboxSignal _outboxSignal;

    public ForgotPasswordCommandHandler(
        IUnitOfWork unitOfWork,
        IOptions<AppSettings> appSettings,
        IOptions<OutboxSettings> outboxSettings,
        IOutboxProcessor outboxProcessor,
        OutboxSignal outboxSignal)
    {
        _unitOfWork = unitOfWork;
        _appSettings = appSettings;
        _outboxSettings = outboxSettings;
        _outboxProcessor = outboxProcessor;
        _outboxSignal = outboxSignal;
    }

    public async Task<Result<bool>> HandleAsync(ForgotPasswordCommand command, CancellationToken cancellationToken)
    {
        var email = command.Email.Trim().ToLowerInvariant();
        var user = await _unitOfWork.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        // Anti-enumeration: always return success even when the account doesn't exist or is inactive.
        if (user is null || !user.IsActive)
            return Result<bool>.Success(true);

        var now = DateTime.UtcNow;
        var expiryMinutes = Math.Clamp(_appSettings.Value.PasswordResetExpiryMinutes, 5, 1440);

        // Invalidate any previously issued unused tokens for this user.
        var previousTokens = await _unitOfWork.PasswordResetTokens.FindAsync(
            t => t.UserId == user.Id && t.UsedAt == null, cancellationToken);
        foreach (var prev in previousTokens)
            prev.MarkUsed(now);

        var rawToken = GenerateBase64UrlToken();
        var tokenHash = HashToken(rawToken);

        await _unitOfWork.PasswordResetTokens.AddAsync(new PasswordResetToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = now.AddMinutes(expiryMinutes),
            CreatedAt = now
        }, cancellationToken);

        var resetUrl = $"{_appSettings.Value.NormalizedPublicUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";
        var emailMessage = NotificationEmails.CreatePasswordReset(
            user.Email,
            $"{user.FirstName} {user.LastName}".Trim(),
            resetUrl,
            expiryMinutes);

        var outbox = new OutboxMessage
        {
            Channel = OutboxChannel.Email,
            Status = OutboxStatus.Pending,
            RecipientUserId = user.Id,
            NotificationId = null,
            PayloadJson = JsonSerializer.Serialize(emailMessage, JsonOptions),
            MaxAttempts = _outboxSettings.Value.MaxAttempts,
            NextAttemptAt = now,
            CreatedAt = now
        };

        await _unitOfWork.OutboxMessages.AddAsync(outbox, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (_outboxSettings.Value.Enabled)
        {
            _outboxSignal.Notify();
        }
        else
        {
            try
            {
                await _outboxProcessor.TrySendEmailByIdAsync(outbox.Id, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Leave Pending in the outbox for retry.
            }
        }

        return Result<bool>.Success(true);
    }

    internal static string GenerateBase64UrlToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    internal static string HashToken(string rawToken) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
