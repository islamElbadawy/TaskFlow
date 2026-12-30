namespace TaskFlow.Application.Common.Settings;

public sealed class MediaSettings
{
    public const string SectionName = "Media";

    public string? RootDir { get; set; }
    public bool WorkerEnabled { get; set; } = true;
    public int MaxAttachmentsPerTask { get; set; } = 10;
    public int RecoveryIntervalMinutes { get; set; } = 2;
}
