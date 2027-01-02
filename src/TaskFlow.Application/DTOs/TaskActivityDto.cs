namespace TaskFlow.Application.DTOs;

public record TaskActivityDto(
    Guid Id,
    Guid TaskId,
    Guid? ActorUserId,
    string ActorName,
    string? ActorAvatarUrl,
    string Action,
    string? FromValue,
    string? ToValue,
    DateTime CreatedAt
);
