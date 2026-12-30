namespace TaskFlow.Application.DTOs;

public record TaskDto(
    Guid Id,
    Guid TeamId,
    string TeamName,
    string Title,
    string Description,
    string Status,
    int Position,
    string Priority,
    DateTime? DueDate,
    Guid CreatedById,
    string CreatedByName,
    Guid? AssignedToId,
    string? AssignedToName,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    int CommentsCount,
    string? AssignedToAvatarUrl = null,
    string? CreatedByAvatarUrl = null
);
