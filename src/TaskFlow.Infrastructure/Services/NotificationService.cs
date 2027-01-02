using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Email;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Application.Queries.Notifications;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Domain.Interfaces;
using TaskFlow.Infrastructure.Data.Context;

namespace TaskFlow.Infrastructure.Services;

/// <summary>
/// Scoped (one per request): stages each <see cref="Notification"/> alongside its <see cref="OutboxMessage"/> rows
/// (<see cref="OutboxChannel.Push"/>, plus <see cref="OutboxChannel.Email"/> for emailed notification types) so all
/// commit atomically in the caller's <see cref="IUnitOfWork.SaveChangesAsync"/> transaction.
/// Publishing delivers Push immediately to online users (leaving offline users Pending for session-open flush)
/// and attempts best-effort immediate Email delivery via <see cref="IOutboxProcessor"/>.
/// </summary>
public class NotificationService : INotificationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IUnitOfWork _unitOfWork;
    private readonly ApplicationDbContext _db;
    private readonly IRealTimeNotifier _notifier;
    private readonly IUserConnectionTracker _connectionTracker;
    private readonly IOutboxProcessor _outboxProcessor;
    private readonly OutboxSignal _outboxSignal;
    private readonly IOptions<OutboxSettings> _outboxSettings;
    private readonly IOptions<AppSettings> _appSettings;
    private readonly ILogger<NotificationService> _logger;
    private readonly List<StagedEntry> _staged = new();

    public NotificationService(
        IUnitOfWork unitOfWork,
        ApplicationDbContext db,
        IRealTimeNotifier notifier,
        IUserConnectionTracker connectionTracker,
        IOutboxProcessor outboxProcessor,
        OutboxSignal outboxSignal,
        IOptions<OutboxSettings> outboxSettings,
        IOptions<AppSettings> appSettings,
        ILogger<NotificationService> logger)
    {
        _unitOfWork = unitOfWork;
        _db = db;
        _notifier = notifier;
        _connectionTracker = connectionTracker;
        _outboxProcessor = outboxProcessor;
        _outboxSignal = outboxSignal;
        _outboxSettings = outboxSettings;
        _appSettings = appSettings;
        _logger = logger;
    }

    public async Task StageAsync(Guid userId, NotificationType type, string message, Guid? relatedTaskId,
        CancellationToken cancellationToken = default, Guid? relatedTeamId = null, bool sendEmail = false,
        string? emailTitle = null, string? emailBody = null)
    {
        await StageBatchAsync(
            [new NotificationStageItem(userId, type, message, relatedTaskId, relatedTeamId, sendEmail, emailTitle, emailBody)],
            cancellationToken);
    }

    public async Task StageBatchAsync(IReadOnlyList<NotificationStageItem> items,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return;

        var emailItems = items
            .Where(i => i.SendEmail || NotificationEmails.IsEmailed(i.Type))
            .ToList();

        Dictionary<Guid, (string FirstName, string LastName, string Email)> activeUsers = [];
        Dictionary<Guid, (string Title, DateTime? DueDate)> relatedTasks = [];

        if (emailItems.Count > 0)
        {
            var emailUserIds = emailItems.Select(i => i.UserId).Distinct().ToList();
            HashSet<Guid> trackedUserIds = [];
            foreach (var entry in _db.ChangeTracker.Entries<User>())
            {
                if (!emailUserIds.Contains(entry.Entity.Id))
                    continue;
                trackedUserIds.Add(entry.Entity.Id);
                if (entry.Entity.IsActive)
                    activeUsers[entry.Entity.Id] = (entry.Entity.FirstName, entry.Entity.LastName, entry.Entity.Email);
            }

            var missingUserIds = emailUserIds.Where(id => !trackedUserIds.Contains(id)).ToList();
            if (missingUserIds.Count > 0)
            {
                var dbUsers = await _unitOfWork.Users.ListAsync(
                    u => missingUserIds.Contains(u.Id) && u.IsActive,
                    u => new { u.Id, u.FirstName, u.LastName, u.Email },
                    cancellationToken);
                foreach (var u in dbUsers)
                    activeUsers[u.Id] = (u.FirstName, u.LastName, u.Email);
            }

            var emailTaskIds = emailItems
                .Where(i => i.RelatedTaskId.HasValue)
                .Select(i => i.RelatedTaskId!.Value)
                .Distinct()
                .ToList();
            if (emailTaskIds.Count > 0)
            {
                // Include unsaved/modified tasks already tracked in this Unit of Work (e.g. CreateTask before SaveChanges).
                foreach (var entry in _db.ChangeTracker.Entries<TaskItem>())
                {
                    if (emailTaskIds.Contains(entry.Entity.Id))
                        relatedTasks[entry.Entity.Id] = (entry.Entity.Title, entry.Entity.DueDate);
                }

                var missingTaskIds = emailTaskIds.Where(id => !relatedTasks.ContainsKey(id)).ToList();
                if (missingTaskIds.Count > 0)
                {
                    var dbTasks = await _unitOfWork.TasksItems.ListAsync(
                        t => missingTaskIds.Contains(t.Id),
                        t => new { t.Id, t.Title, t.DueDate },
                        cancellationToken);
                    foreach (var t in dbTasks)
                        relatedTasks[t.Id] = (t.Title, t.DueDate);
                }
            }
        }

        var now = DateTime.UtcNow;
        var maxAttempts = _outboxSettings.Value.MaxAttempts;

        foreach (var item in items)
        {
            var notification = new Notification
            {
                UserId = item.UserId,
                Message = item.Message,
                Type = item.Type,
                IsRead = false,
                RelatedTaskId = item.RelatedTaskId,
                RelatedTeamId = item.RelatedTeamId,
                CreatedAt = now
            };

            await _unitOfWork.Notifications.AddAsync(notification, cancellationToken);

            var pushOutbox = new OutboxMessage
            {
                Channel = OutboxChannel.Push,
                Status = OutboxStatus.Pending,
                RecipientUserId = item.UserId,
                NotificationId = notification.Id,
                PayloadJson = JsonSerializer.Serialize(NotificationProjections.ToDtoFromEntity(notification), JsonOptions),
                MaxAttempts = maxAttempts,
                NextAttemptAt = now,
                CreatedAt = now
            };

            await _unitOfWork.OutboxMessages.AddAsync(pushOutbox, cancellationToken);

            OutboxMessage? emailOutbox = null;
            if ((item.SendEmail || NotificationEmails.IsEmailed(item.Type)) &&
                activeUsers.TryGetValue(item.UserId, out var recipient))
            {
                var taskInfo = item.RelatedTaskId is { } taskId && relatedTasks.TryGetValue(taskId, out var info)
                    ? info
                    : ((string Title, DateTime? DueDate)?)null;

                var recipientName = $"{recipient.FirstName} {recipient.LastName}".Trim();
                var emailMessage = item.Type == NotificationType.SystemAnnouncement && !string.IsNullOrWhiteSpace(item.EmailTitle)
                    ? NotificationEmails.CreateAnnouncement(
                        recipient.Email,
                        recipientName,
                        item.EmailTitle,
                        item.EmailBody ?? item.Message,
                        _appSettings.Value.NormalizedPublicUrl)
                    : NotificationEmails.Create(
                        item.Type,
                        recipient.Email,
                        recipientName,
                        item.Message,
                        taskInfo?.Title,
                        taskInfo?.DueDate);

                emailOutbox = new OutboxMessage
                {
                    Channel = OutboxChannel.Email,
                    Status = OutboxStatus.Pending,
                    RecipientUserId = item.UserId,
                    NotificationId = notification.Id,
                    PayloadJson = JsonSerializer.Serialize(emailMessage, JsonOptions),
                    MaxAttempts = maxAttempts,
                    NextAttemptAt = now,
                    CreatedAt = now
                };

                await _unitOfWork.OutboxMessages.AddAsync(emailOutbox, cancellationToken);
            }

            _staged.Add(new StagedEntry(notification, pushOutbox, emailOutbox));
        }
    }

    public async Task PublishStagedAsync(CancellationToken cancellationToken = default)
    {
        var toPublish = _staged.ToList();
        _staged.Clear();

        var pushUpdated = false;
        foreach (var entry in toPublish)
        {
            if (!_connectionTracker.IsOnline(entry.Notification.UserId))
                continue;

            try
            {
                await _notifier.SendAsync(entry.Notification.UserId,
                    NotificationProjections.ToDtoFromEntity(entry.Notification));
                entry.PushOutbox.MarkSent(DateTime.UtcNow);
                pushUpdated = true;
            }
            catch (Exception ex)
            {
                // Leave Pending so NotificationHub.OnConnectedAsync flushes it on the next open session.
                _logger.LogWarning(ex,
                    "Real-time push of notification {NotificationId} to user {UserId} failed; leaving outbox {OutboxMessageId} Pending",
                    entry.Notification.Id, entry.Notification.UserId, entry.PushOutbox.Id);
            }
        }

        if (pushUpdated)
        {
            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Failed to update delivered push outbox row(s) to Sent");
            }
        }

        var hasEmails = toPublish.Any(e => e.EmailOutbox is not null);
        if (!hasEmails)
            return;

        // When the background worker is enabled, wake it immediately so HTTP requests never block on SMTP.
        if (_outboxSettings.Value.Enabled)
        {
            _outboxSignal.Notify();
            return;
        }

        // When the background worker is disabled (e.g. integration tests), send inline against the configured sender.
        foreach (var entry in toPublish)
        {
            if (entry.EmailOutbox is null)
                continue;

            try
            {
                await _outboxProcessor.TrySendEmailByIdAsync(entry.EmailOutbox.Id, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Leave Pending for the scheduled OutboxProcessorWorker retry loop.
                _logger.LogWarning(ex, "Immediate email delivery for outbox {OutboxMessageId} failed",
                    entry.EmailOutbox.Id);
            }
        }
    }

    public async Task CreateNotificationAsync(Guid userId, string message, NotificationType type,
        Guid? relatedTaskId = null, CancellationToken cancellationToken = default, Guid? relatedTeamId = null)
    {
        await StageAsync(userId, type, message, relatedTaskId, cancellationToken, relatedTeamId);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await PublishStagedAsync(cancellationToken);
    }

    private sealed record StagedEntry(Notification Notification, OutboxMessage PushOutbox, OutboxMessage? EmailOutbox);
}
