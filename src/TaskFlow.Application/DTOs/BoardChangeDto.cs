namespace TaskFlow.Application.DTOs;

public record BoardChangeDto(Guid TeamId, Guid TaskId, string Action, Guid? ActorId = null);
