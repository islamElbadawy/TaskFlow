namespace TaskFlow.Application.DTOs;

/// <summary>A user account. <see cref="IsActive"/> false: deactivated account, can't log in or use old tokens.</summary>
public record UserDto(
    Guid Id,
    string FirstName,
    string LastName,
    string FullName,
    string Email,
    bool IsActive,
    DateTime CreatedAt,
    bool HasPassword = true,
    bool IsSuperAdmin = false,
    string? AvatarUrl = null
);
