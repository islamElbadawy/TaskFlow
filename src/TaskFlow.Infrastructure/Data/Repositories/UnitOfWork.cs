using Microsoft.EntityFrameworkCore;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;
using TaskFlow.Infrastructure.Data.Context;

namespace TaskFlow.Infrastructure.Data.Repositories;

// The DbContext is scoped and owned by the DI container, so the unit of work never disposes it.
public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _context;
    public IRepository<User> Users { get; }
    public IRepository<Team> Teams { get; }
    public IRepository<TeamMember> TeamMembers { get; }
    public IRepository<TaskItem> TasksItems { get; }
    public IRepository<Comment> Comments { get; }
    public IRepository<Notification> Notifications { get; }
    public IRepository<OutboxMessage> OutboxMessages { get; }
    public IRepository<SystemAnnouncement> SystemAnnouncements { get; }
    public IRepository<MediaAsset> MediaAssets { get; }
    public IRepository<PasswordResetToken> PasswordResetTokens { get; }
    public IRepository<AuditLog> AuditLogs { get; }
    public IRepository<TaskActivity> TaskActivities { get; }

    public UnitOfWork(ApplicationDbContext context)
    {
        _context = context;
        Users = new Repository<User>(_context);
        Teams = new Repository<Team>(_context);
        TeamMembers = new Repository<TeamMember>(_context);
        TasksItems = new Repository<TaskItem>(_context);
        Comments = new Repository<Comment>(_context);
        Notifications = new Repository<Notification>(_context);
        OutboxMessages = new Repository<OutboxMessage>(_context);
        SystemAnnouncements = new Repository<SystemAnnouncement>(_context);
        MediaAssets = new Repository<MediaAsset>(_context);
        PasswordResetTokens = new Repository<PasswordResetToken>(_context);
        AuditLogs = new Repository<AuditLog>(_context);
        TaskActivities = new Repository<TaskActivity>(_context);
    }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        return _context.SaveChangesAsync(cancellationToken);
    }

    public Task<int> MarkAllNotificationsReadAsync(Guid userId, CancellationToken cancellationToken = default) =>
        _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(n => n.IsRead, true)
                .SetProperty(n => n.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

    public Task<int> UnassignOpenTeamTasksAsync(Guid teamId, Guid userId, CancellationToken cancellationToken = default) =>
        _context.Tasks
            .Where(t => t.TeamId == teamId && t.AssignedToUserId == userId && t.Status != TaskItemStatus.Done)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.AssignedToUserId, (Guid?)null)
                .SetProperty(t => t.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> action,
        CancellationToken cancellationToken = default)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async ct =>
        {
            await using var tx = await _context.Database.BeginTransactionAsync(ct);
            await action(ct);
            await tx.CommitAsync(ct);
        }, cancellationToken);
    }
}
