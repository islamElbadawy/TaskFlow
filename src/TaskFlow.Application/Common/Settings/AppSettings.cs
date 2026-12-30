namespace TaskFlow.Application.Common.Settings;

public sealed class AppSettings
{
    public const string SectionName = "App";

    public string PublicUrl { get; set; } = "http://localhost:4200";
    public int PasswordResetExpiryMinutes { get; set; } = 30;

    public string NormalizedPublicUrl =>
        (string.IsNullOrWhiteSpace(PublicUrl) ? "http://localhost:4200" : PublicUrl).Trim().TrimEnd('/');
}
