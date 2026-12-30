namespace TaskFlow.Application.Common.Interfaces;

public record GoogleUserInfo(
    string Subject,
    string Email,
    bool EmailVerified,
    string FirstName,
    string LastName
);

public interface IGoogleTokenValidator
{
    /// <summary>Validates a Google ID token against the configured Client ID; returns null if invalid.</summary>
    Task<GoogleUserInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken = default);
}
