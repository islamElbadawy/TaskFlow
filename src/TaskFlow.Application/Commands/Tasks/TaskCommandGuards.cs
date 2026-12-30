using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Commands.Tasks;

/// <summary>Checks shared by the task command handlers.</summary>
internal static class TaskCommandGuards
{
    /// <summary>Null if the user can be assigned a task in <paramref name="teamId"/>, otherwise the validation message.</summary>
    public static async Task<string?> CheckAssigneeAsync(this IUnitOfWork unitOfWork, Guid teamId, Guid assigneeId,
        CancellationToken cancellationToken)
    {
        var assignee = (await unitOfWork.Users.ListAsync(u => u.Id == assigneeId, u => new { u.IsActive },
            cancellationToken)).SingleOrDefault();

        if (assignee is null)
            return "Assigned user not found";

        if (!assignee.IsActive)
            return "Assigned user is inactive";

        var isMember = await unitOfWork.TeamMembers.AnyAsync(
            m => m.TeamId == teamId && m.UserId == assigneeId, cancellationToken);

        return isMember ? null : "Assigned user is not a member of this team";
    }
}
