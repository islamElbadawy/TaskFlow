using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>
/// Board order inside a team's status column using sparse integer gaps (<see cref="PositionStep"/>).
/// Typical drags update only a single task row; rebalancing occurs only when an adjacent gap is exhausted or overflows.
/// </summary>
internal static class TaskPositions
{
    public const int PositionStep = 1024;

    /// <summary>The position just after the last task in <paramref name="status"/> inside <paramref name="teamId"/>.</summary>
    public static async Task<int> NextPositionAsync(this IRepository<TaskItem> tasks, Guid teamId, TaskItemStatus status,
        CancellationToken cancellationToken)
    {
        var last = await tasks.ListAsync(t => t.TeamId == teamId && t.Status == status,
            orderBy: t => t.Position, descending: true,
            skip: 0, take: 1, selector: t => (int?)t.Position, cancellationToken);

        if (last.FirstOrDefault() is not { } maxPosition)
            return 0;

        var next = (long)maxPosition + PositionStep;
        return next <= int.MaxValue ? (int)next : int.MaxValue;
    }

    /// <summary>The column's current order, with the same tie-breaks the board reads use.</summary>
    public static List<TaskItem> InBoardOrder(this IEnumerable<TaskItem> column) =>
        column.OrderBy(t => t.Position).ThenBy(t => t.CreatedAt).ThenBy(t => t.Id).ToList();

    /// <summary>Numbers <paramref name="orderedColumn"/> with sparse gaps (0, 1024, 2048, ...). Unchanged positions aren't written.</summary>
    public static void RenumberSparse(this IReadOnlyList<TaskItem> orderedColumn)
    {
        for (var i = 0; i < orderedColumn.Count; i++)
            orderedColumn[i].Position = i * PositionStep;
    }
}
