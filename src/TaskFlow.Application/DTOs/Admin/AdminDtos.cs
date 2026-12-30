namespace TaskFlow.Application.DTOs.Admin;

/// <summary>Metadata-only team view for Super Admin (never exposes task titles, descriptions, comments, or members).</summary>
public record AdminTeamDto(
    Guid Id,
    string Name,
    bool IsSuspended,
    string? SuspensionReason,
    DateTime? SuspendedAt,
    int MemberCount,
    int TaskCount,
    DateTime CreatedAt
);

public record AnnouncementDto(
    Guid Id,
    string Title,
    string Message,
    string TargetAudience,
    bool SendEmail,
    int RecipientCount,
    string? CreatedByName,
    DateTime CreatedAt
);
