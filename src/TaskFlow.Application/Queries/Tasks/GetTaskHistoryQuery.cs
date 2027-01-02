using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Results;
using TaskFlow.Application.DTOs;
using TaskFlow.Application.DTOs.Pagination;

namespace TaskFlow.Application.Queries.Tasks;

public class GetTaskHistoryQuery : IQuery<Result<PaginatedList<TaskActivityDto>>>
{
    public Guid TaskId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
}
