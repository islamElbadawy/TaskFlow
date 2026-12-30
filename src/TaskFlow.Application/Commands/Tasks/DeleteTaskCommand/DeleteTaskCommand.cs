using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>Metadata returned internally after deletion so SignalR notifies only the deleted task's team.</summary>
public record DeletedTaskInfo(Guid TeamId, Guid TaskId, Guid CreatedById, Guid? AssignedToId);

/// <summary>DELETE /api/tasks/{id}.</summary>
public class DeleteTaskCommand : ICommand<Result<DeletedTaskInfo>>
{
    public Guid TaskId { get; set; }
}
