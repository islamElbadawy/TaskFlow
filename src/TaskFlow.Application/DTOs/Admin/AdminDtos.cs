namespace TaskFlow.Application.DTOs.Admin;

/// <summary>Metadata-only team view for Super Admin (never exposes task titles, descriptions, or comments).</summary>
public record AdminTeamDto(
    Guid Id,
    string Name,
    bool IsSuspended,
    string? SuspensionReason,
    DateTime? SuspendedAt,
    int MemberCount,
    int TaskCount,
    DateTime CreatedAt,
    Guid? CreatedByUserId,
    string? CreatedByName,
    string? CreatedByEmail
);

public record AdminTeamMemberDto(
    Guid UserId,
    string FullName,
    string Email,
    string Role,
    bool IsActive,
    bool IsSuperAdmin,
    string? AvatarUrl,
    DateTime JoinedAt
);

/// <summary>Super Admin view of a team including creator and member roster (never task content or comments).</summary>
public record AdminTeamDetailDto(
    Guid Id,
    string Name,
    string Description,
    bool IsSuspended,
    string? SuspensionReason,
    DateTime? SuspendedAt,
    string? SuspendedByName,
    Guid? CreatedByUserId,
    string? CreatedByName,
    string? CreatedByEmail,
    int MemberCount,
    int TaskCount,
    DateTime CreatedAt,
    IReadOnlyList<AdminTeamMemberDto> Members
);

public record AdminUserDto(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    bool IsActive,
    bool IsSuperAdmin,
    bool HasPassword,
    bool HasGoogle,
    string? AvatarUrl,
    int TeamCount,
    int CreatedTeamsCount,
    DateTime CreatedAt
);

public record AuditLogDto(
    Guid Id,
    Guid? ActorUserId,
    string ActorName,
    string ActorEmail,
    string Action,
    string TargetType,
    Guid? TargetId,
    string? TargetLabel,
    string? Details,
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
