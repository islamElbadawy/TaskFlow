namespace TaskFlow.Application.DTOs;

/// <summary>A task as shown in lists: everything except the (potentially long) description.</summary>
public record TaskListDto(
    Guid Id,
    Guid TeamId,
    string TeamName,
    string Title,
    string Status,
    int Position,
    string Priority,
    DateTime? DueDate,
    bool IsOverdue,
    Guid CreatedById,
    string CreatedByName,
    Guid? AssignedToId,
    string? AssignedToName,
    int CommentsCount,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    string? AssignedToAvatarUrl = null,
    string? CreatedByAvatarUrl = null
);
