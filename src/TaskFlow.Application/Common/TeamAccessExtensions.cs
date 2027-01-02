using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;

namespace TaskFlow.Application.Common;

public readonly record struct TeamAccessInfo(TeamRole Role, bool IsSuspended, string? SuspensionReason);

public readonly record struct TeamLookupAccess(bool Exists, TeamAccessInfo? Access);

/// <summary>Shared team membership, suspension lockout, and Super Admin checks.</summary>
public static class TeamAccessExtensions
{
    public const string TeamNotFoundMessage = "Team not found";
    public const string NotTeamMemberMessage = "You are not a member of this team.";
    public const string SuperAdminForbiddenMessage = "Super Admin access is required.";

    public static string SuspendedMessage(string? reason) =>
        string.IsNullOrWhiteSpace(reason)
            ? "This team has been suspended by an administrator."
            : $"This team has been suspended: {reason}";

    /// <summary>Returns whether <paramref name="teamId"/> exists alongside the caller's role and suspension state in one query.</summary>
    public static async Task<TeamLookupAccess> GetTeamAccessWithExistenceAsync(this IUnitOfWork unitOfWork, Guid teamId,
        Guid userId, CancellationToken cancellationToken)
    {
        var row = (await unitOfWork.Teams.ListAsync(
            t => t.Id == teamId,
            t => new
            {
                t.IsSuspended,
                t.SuspensionReason,
                Role = t.Members.Where(m => m.UserId == userId).Select(m => (TeamRole?)m.Role).FirstOrDefault()
            },
            cancellationToken)).SingleOrDefault();

        if (row is null)
            return new TeamLookupAccess(false, null);

        return new TeamLookupAccess(true,
            row.Role is { } role ? new TeamAccessInfo(role, row.IsSuspended, row.SuspensionReason) : null);
    }

    /// <summary>Returns the caller's role and team suspension state, or null if not a member.</summary>
    public static async Task<TeamAccessInfo?> GetTeamAccessAsync(this IUnitOfWork unitOfWork, Guid teamId, Guid userId,
        CancellationToken cancellationToken)
    {
        var row = (await unitOfWork.TeamMembers.ListAsync(
            m => m.TeamId == teamId && m.UserId == userId,
            m => new { m.Role, m.Team.IsSuspended, m.Team.SuspensionReason },
            cancellationToken)).SingleOrDefault();

        return row is null ? null : new TeamAccessInfo(row.Role, row.IsSuspended, row.SuspensionReason);
    }

    /// <summary>Returns the caller's role in <paramref name="teamId"/>, or null if not a member.</summary>
    public static async Task<TeamRole?> GetTeamRoleAsync(this IUnitOfWork unitOfWork, Guid teamId, Guid userId,
        CancellationToken cancellationToken) =>
        (await unitOfWork.TeamMembers.ListAsync(
            m => m.TeamId == teamId && m.UserId == userId,
            m => (TeamRole?)m.Role,
            cancellationToken)).SingleOrDefault();

    /// <summary>True when <paramref name="userId"/> is an active Super Admin in the database.</summary>
    public static Task<bool> IsSuperAdminAsync(this IUnitOfWork unitOfWork, Guid userId,
        CancellationToken cancellationToken) =>
        unitOfWork.Users.AnyAsync(u => u.Id == userId && u.IsActive && u.IsSuperAdmin, cancellationToken);

    /// <summary>True when <paramref name="userId"/> is an active Admin in <paramref name="teamId"/> and no other active
    /// Admin exists in that team.</summary>
    public static async Task<bool> IsLastActiveTeamAdminAsync(this IUnitOfWork unitOfWork, Guid teamId, Guid userId,
        CancellationToken cancellationToken)
    {
        var isTargetActiveAdmin = await unitOfWork.TeamMembers.AnyAsync(
            m => m.TeamId == teamId && m.UserId == userId && m.Role == TeamRole.Admin && m.User.IsActive,
            cancellationToken);
        if (!isTargetActiveAdmin)
            return false;

        var activeAdmins = await unitOfWork.TeamMembers.CountAsync(
            m => m.TeamId == teamId && m.Role == TeamRole.Admin && m.User.IsActive,
            cancellationToken);
        return activeAdmins <= 1;
    }

    /// <summary>Returns user IDs that should receive real-time board updates for a task in <paramref name="teamId"/>:
    /// all active Managers/Admins in the team plus the task's creator and assignee.</summary>
    public static async Task<IReadOnlyCollection<Guid>> GetTeamBoardRecipientIdsAsync(
        this IUnitOfWork unitOfWork, Guid teamId, Guid creatorId, Guid? assigneeId,
        CancellationToken cancellationToken)
    {
        var privilegedIds = await unitOfWork.TeamMembers.ListAsync(
            m => m.TeamId == teamId && (m.Role == TeamRole.Admin || m.Role == TeamRole.Manager) && m.User.IsActive,
            m => m.UserId,
            cancellationToken);

        var recipients = new HashSet<Guid>(privilegedIds) { creatorId };
        if (assigneeId is { } id && id != Guid.Empty)
            recipients.Add(id);

        return recipients;
    }
}
