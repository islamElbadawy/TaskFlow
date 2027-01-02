using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Notifications;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Auth;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Users.GoogleLoginCommand;

public class GoogleLoginCommandHandler : ICommandHandler<GoogleLoginCommand, Result<LoginResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IGoogleTokenValidator _googleTokenValidator;
    private readonly IJwtService _jwtService;
    private readonly IOptions<GoogleAuthSettings> _googleSettings;

    public GoogleLoginCommandHandler(
        IUnitOfWork unitOfWork,
        IGoogleTokenValidator googleTokenValidator,
        IJwtService jwtService,
        IOptions<GoogleAuthSettings> googleSettings)
    {
        _unitOfWork = unitOfWork;
        _googleTokenValidator = googleTokenValidator;
        _jwtService = jwtService;
        _googleSettings = googleSettings;
    }

    public async Task<Result<LoginResponse>> HandleAsync(GoogleLoginCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!_googleSettings.Value.IsConfigured)
            return Result<LoginResponse>.Validation("Google sign-in is not configured.");

        var info = await _googleTokenValidator.ValidateAsync(command.IdToken, cancellationToken);
        if (info is null || string.IsNullOrWhiteSpace(info.Subject) || string.IsNullOrWhiteSpace(info.Email))
            return Result<LoginResponse>.Unauthorized("Invalid Google token");

        if (!info.EmailVerified)
            return Result<LoginResponse>.Unauthorized("Google account email is not verified");

        var email = info.Email.Trim().ToLowerInvariant();
        var user = await _unitOfWork.Users.FirstOrDefaultAsync(u => u.GoogleId == info.Subject, cancellationToken)
                   ?? await _unitOfWork.Users.FirstOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is not null)
        {
            if (!user.IsActive)
                return Result<LoginResponse>.Unauthorized("Invalid email or password");

            if (user.GoogleId is null)
            {
                user.GoogleId = info.Subject;
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            else if (user.GoogleId != info.Subject)
            {
                return Result<LoginResponse>.Unauthorized("Invalid Google token");
            }
        }
        else
        {
            var localPart = email.Split('@')[0];
            var firstName = Truncate(string.IsNullOrWhiteSpace(info.FirstName) ? localPart : info.FirstName, 100);
            var lastName = Truncate(info.LastName, 100);

            user = new User
            {
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                GoogleId = info.Subject,
                PasswordHash = null,
                IsActive = true
            };

            await _unitOfWork.Users.AddAsync(user, cancellationToken);
            await _unitOfWork.Notifications.AddAsync(WelcomeNotification.Create(user.Id), cancellationToken);
            await _unitOfWork.AuditLogs.AddAsync(AuditLog.Create(
                user.Id,
                user.FullName,
                user.Email,
                AuditActions.UserRegistered,
                AuditTargetTypes.User,
                user.Id,
                $"{user.FullName} ({user.Email})",
                "Google Sign-In"), cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
        }

        var (token, expiresAt) = _jwtService.GenerateToken(user);

        var userDto = new UserDto(
            Id: user.Id,
            FirstName: user.FirstName,
            LastName: user.LastName,
            FullName: $"{user.FirstName} {user.LastName}".Trim(),
            Email: user.Email,
            IsActive: user.IsActive,
            CreatedAt: user.CreatedAt,
            HasPassword: user.HasPassword,
            IsSuperAdmin: user.IsSuperAdmin,
            AvatarUrl: TaskFlow.Application.Common.Media.MediaUrls.Avatar(user.AvatarMediaId)
        );

        return Result<LoginResponse>.Success(new LoginResponse(token, userDto, expiresAt));
    }

    private static string Truncate(string? value, int maxLength)
    {
        var trimmed = (value ?? string.Empty).Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
