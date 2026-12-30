namespace TaskFlow.Application.Common.Settings;

public sealed class GoogleAuthSettings
{
    public const string SectionName = "GoogleAuth";

    /// <summary>Google OAuth 2.0 Web Client ID (also read from the <c>GOOGLE_CLIENT_ID</c> env variable).</summary>
    public string ClientId { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId);
}
