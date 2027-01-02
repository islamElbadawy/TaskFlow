using TaskFlow.Domain.Entities;

namespace TaskFlow.Domain.Interfaces;

// Not IDisposable: the DbContext behind it is owned and disposed by the DI container.
public interface IUnitOfWork
{
    IRepository<User> Users { get; }
    IRepository<Team> Teams { get; }
    IRepository<TeamMember> TeamMembers { get; }
    IRepository<TaskItem> TasksItems { get; }
    IRepository<Comment> Comments { get; }
    IRepository<Notification> Notifications { get; }
    IRepository<OutboxMessage> OutboxMessages { get; }
    IRepository<SystemAnnouncement> SystemAnnouncements { get; }
    IRepository<MediaAsset> MediaAssets { get; }
    IRepository<PasswordResetToken> PasswordResetTokens { get; }
    IRepository<AuditLog> AuditLogs { get; }
    IRepository<TaskActivity> TaskActivities { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<int> MarkAllNotificationsReadAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<int> UnassignOpenTeamTasksAsync(Guid teamId, Guid userId, CancellationToken cancellationToken = default);
    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken = default);
}
