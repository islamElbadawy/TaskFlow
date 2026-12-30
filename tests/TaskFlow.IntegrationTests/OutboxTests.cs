using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>Integration tests for the transactional outbox (run via <see cref="IOutboxProcessor"/>).</summary>
[Collection(ApiCollection.Name)]
public sealed class OutboxTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Assigning_a_task_atomically_stages_notification_and_push_plus_email_outbox_rows()
    {
        var creator = await factory.RegisterAsync("OutboxCreator");
        var assignee = await factory.RegisterAsync("OutboxAssignee");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Outbox Team 1");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);

        var taskId = await CreateTaskAsync(creator.Client, teamId, "Outbox: atomic write", assignee.Id);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var notification = await db.Notifications
            .AsNoTracking()
            .SingleAsync(n => n.UserId == assignee.Id && n.RelatedTaskId == taskId);

        var outboxRows = await db.OutboxMessages
            .AsNoTracking()
            .Where(m => m.NotificationId == notification.Id)
            .ToListAsync();

        Assert.Equal(2, outboxRows.Count);

        var push = Assert.Single(outboxRows, m => m.Channel == OutboxChannel.Push);
        Assert.Equal(OutboxStatus.Pending, push.Status);
        Assert.Contains("Outbox: atomic write", push.PayloadJson);

        var email = Assert.Single(outboxRows, m => m.Channel == OutboxChannel.Email);
        Assert.Equal(OutboxStatus.Sent, email.Status);
        Assert.NotNull(email.ProcessedAt);
        Assert.Contains(assignee.Email, email.PayloadJson);

        var commentResp = await creator.Client.PostAsJsonAsync($"/api/tasks/{taskId}/comments", new { content = "Ping" });
        Assert.Equal(HttpStatusCode.OK, commentResp.StatusCode);

        var commentNotification = await db.Notifications
            .AsNoTracking()
            .SingleAsync(n => n.UserId == assignee.Id && n.Type == NotificationType.CommentAdded);

        var commentPush = Assert.Single(await db.OutboxMessages
            .AsNoTracking()
            .Where(m => m.NotificationId == commentNotification.Id)
            .ToListAsync());
        Assert.Equal(OutboxChannel.Push, commentPush.Channel);
    }

    [Fact]
    public async Task Online_user_receives_immediate_push_and_offline_user_flushes_on_session_open()
    {
        var creator = await factory.RegisterAsync("PushCreator");
        var onlineUser = await factory.RegisterAsync("OnlineUser");
        var offlineUser = await factory.RegisterAsync("OfflineUser");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Outbox Team 2");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, onlineUser.Email);
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, offlineUser.Email);

        var onlineReceived = new TaskCompletionSource<NotificationBody>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (var onlineHub = BuildConnection(onlineUser.Token))
        {
            onlineHub.On<NotificationBody>("ReceiveNotification", n =>
            {
                if (n.Type == "TaskAssigned")
                    onlineReceived.TrySetResult(n);
            });
            await onlineHub.StartAsync();

            var onlineTaskId = await CreateTaskAsync(creator.Client, teamId, "Outbox: online push", onlineUser.Id);
            var pushed = await onlineReceived.Task.WaitAsync(TimeSpan.FromSeconds(15));
            Assert.Equal("TaskAssigned", pushed.Type);
            Assert.Equal(onlineTaskId, pushed.RelatedTaskId);
        }

        var offlineTaskId = await CreateTaskAsync(creator.Client, teamId, "Outbox: offline push", offlineUser.Id);
        Assert.Equal(HttpStatusCode.OK,
            (await creator.Client.PostAsJsonAsync($"/api/tasks/{offlineTaskId}/comments", new { content = "While offline" })).StatusCode);

        var flushed = new ConcurrentQueue<NotificationBody>();
        var allFlushed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using (var offlineHub = BuildConnection(offlineUser.Token))
        {
            offlineHub.On<NotificationBody>("ReceiveNotification", n =>
            {
                flushed.Enqueue(n);
                if (flushed.Count >= 3) // TeamMemberAdded + TaskAssigned + CommentAdded
                    allFlushed.TrySetResult();
            });
            await offlineHub.StartAsync();
            await allFlushed.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }

        Assert.Contains(flushed, n => n.Type == "TaskAssigned" && n.RelatedTaskId == offlineTaskId);
        Assert.Contains(flushed, n => n.Type == "CommentAdded" && n.RelatedTaskId == offlineTaskId);
    }

    [Fact]
    public async Task FlushPendingPushForUserAsync_skips_deactivated_users()
    {
        var creator = await factory.RegisterAsync("DeactCreator");
        var target = await factory.RegisterAsync("DeactivatedPushUser");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Outbox Team 3");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, target.Email);
        var taskId = await CreateTaskAsync(creator.Client, teamId, "Outbox: deactivated user", target.Id);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users.Where(u => u.Id == target.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));

            var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
            var flushed = await processor.FlushPendingPushForUserAsync(target.Id);
            Assert.Equal(0, flushed);

            var userPushRows = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.RecipientUserId == target.Id && m.Channel == OutboxChannel.Push)
                .ToListAsync();
            var pushRow = Assert.Single(userPushRows, m => m.PayloadJson.Contains(taskId.ToString()));
            Assert.Equal(OutboxStatus.Pending, pushRow.Status);
        }
    }

    [Fact]
    public async Task Failed_email_retries_with_backoff_and_recovers_when_smtp_returns()
    {
        var creator = await factory.RegisterAsync("RetryCreator");
        var assignee = await factory.RegisterAsync("RetryAssignee");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Outbox Team 4");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);

        factory.Emails.FailEmailsTo(assignee.Email, "SMTP 421 temporary outage");
        try
        {
            await CreateTaskAsync(creator.Client, teamId, "Outbox: retry recovery", assignee.Id);

            OutboxMessage emailRow;
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                emailRow = await db.OutboxMessages.AsNoTracking()
                    .SingleAsync(m => m.RecipientUserId == assignee.Id && m.Channel == OutboxChannel.Email);
            }

            Assert.Equal(OutboxStatus.Pending, emailRow.Status);
            Assert.Equal(1, emailRow.AttemptCount);

            factory.Emails.ClearFailureFor(assignee.Email);
            await MakeDueNowAsync(emailRow.Id);

            using (var scope = factory.Services.CreateScope())
            {
                var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
                await processor.ProcessDueEmailsAsync();
            }

            var sent = Assert.Single(factory.Emails.SentTo(assignee.Email));
            Assert.Equal("New task: Outbox: retry recovery", sent.Subject);
        }
        finally
        {
            factory.Emails.ClearFailureFor(assignee.Email);
        }
    }

    [Fact]
    public async Task Email_moves_to_dead_letter_after_exceeding_max_attempts()
    {
        var creator = await factory.RegisterAsync("DeadLetterCreator");
        var assignee = await factory.RegisterAsync("DeadLetterAssignee");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Outbox Team 5");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);

        factory.Emails.FailEmailsTo(assignee.Email, "SMTP 550 mailbox unavailable");
        try
        {
            await CreateTaskAsync(creator.Client, teamId, "Outbox: dead letter", assignee.Id);

            Guid emailRowId;
            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                emailRowId = (await db.OutboxMessages.AsNoTracking()
                    .SingleAsync(m => m.RecipientUserId == assignee.Id && m.Channel == OutboxChannel.Email)).Id;
            }

            for (var expectedAttempt = 2; expectedAttempt <= 5; expectedAttempt++)
            {
                await MakeDueNowAsync(emailRowId);
                using var scope = factory.Services.CreateScope();
                await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessDueEmailsAsync();

                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                var row = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == emailRowId);
                Assert.Equal(expectedAttempt, row.AttemptCount);
                Assert.Equal(expectedAttempt < 5 ? OutboxStatus.Pending : OutboxStatus.DeadLetter, row.Status);
            }
        }
        finally
        {
            factory.Emails.ClearFailureFor(assignee.Email);
        }
    }

    [Fact]
    public async Task CleanupSentMessagesAsync_purges_old_sent_rows_and_keeps_recent_ones()
    {
        var oldSentId = Guid.CreateVersion7();
        var recentSentId = Guid.CreateVersion7();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.OutboxMessages.AddRange(
                new OutboxMessage
                {
                    Id = oldSentId, Channel = OutboxChannel.Email, Status = OutboxStatus.Sent,
                    PayloadJson = "{}", NextAttemptAt = DateTime.UtcNow.AddDays(-10),
                    ProcessedAt = DateTime.UtcNow.AddDays(-10), CreatedAt = DateTime.UtcNow.AddDays(-10)
                },
                new OutboxMessage
                {
                    Id = recentSentId, Channel = OutboxChannel.Email, Status = OutboxStatus.Sent,
                    PayloadJson = "{}", NextAttemptAt = DateTime.UtcNow,
                    ProcessedAt = DateTime.UtcNow, CreatedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();

            var deleted = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().CleanupSentMessagesAsync();
            Assert.True(deleted >= 1);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.OutboxMessages.AnyAsync(m => m.Id == oldSentId));
            Assert.True(await db.OutboxMessages.AnyAsync(m => m.Id == recentSentId));
        }
    }

    [Fact]
    public async Task ProcessDueEmailsAsync_drains_more_than_one_chunk_in_a_single_call()
    {
        var recipient = $"drain.{Guid.NewGuid():N}@taskflow.test";
        var ids = Enumerable.Range(0, 25).Select(_ => Guid.CreateVersion7()).ToList();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var now = DateTime.UtcNow.AddMinutes(-1);
            foreach (var (id, index) in ids.Select((id, i) => (id, i)))
            {
                var payload = System.Text.Json.JsonSerializer.Serialize(
                    new TaskFlow.Application.Common.Email.EmailMessage(
                        recipient, "Drain Tester", $"Drain #{index}", $"Body {index}", $"<p>Body {index}</p>"),
                    new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));

                db.OutboxMessages.Add(new OutboxMessage
                {
                    Id = id,
                    Channel = OutboxChannel.Email,
                    Status = OutboxStatus.Pending,
                    PayloadJson = payload,
                    NextAttemptAt = now,
                    CreatedAt = now
                });
            }
            await db.SaveChangesAsync();

            var sentCount = await scope.ServiceProvider.GetRequiredService<IOutboxProcessor>().ProcessDueEmailsAsync();
            Assert.True(sentCount >= 25);
        }

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var statuses = await db.OutboxMessages.AsNoTracking()
                .Where(m => ids.Contains(m.Id))
                .Select(m => m.Status)
                .ToListAsync();
            Assert.Equal(25, statuses.Count);
            Assert.All(statuses, s => Assert.Equal(OutboxStatus.Sent, s));
        }

        Assert.Equal(25, factory.Emails.SentTo(recipient).Count);
    }

    [Fact]
    public async Task TryDeliverPushByIdAsync_claims_atomically_across_concurrent_callers()
    {
        var user = await factory.RegisterAsync("AtomicPushUser");
        var notificationId = Guid.CreateVersion7();
        var outboxId = Guid.CreateVersion7();
        var dto = new TaskFlow.Application.DTOs.NotificationDto(
            notificationId, "Atomic test", "TaskAssigned", false, null, null, DateTime.UtcNow);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Notifications.Add(new Notification
            {
                Id = notificationId,
                UserId = user.Id,
                Message = dto.Message,
                Type = NotificationType.TaskAssigned,
                IsRead = false,
                CreatedAt = dto.CreatedAt
            });
            db.OutboxMessages.Add(new OutboxMessage
            {
                Id = outboxId,
                Channel = OutboxChannel.Push,
                Status = OutboxStatus.Pending,
                RecipientUserId = user.Id,
                NotificationId = notificationId,
                PayloadJson = System.Text.Json.JsonSerializer.Serialize(
                    dto, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web)),
                NextAttemptAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            using var scope = factory.Services.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
            return await processor.TryDeliverPushByIdAsync(outboxId, user.Id, dto);
        }));

        Assert.Equal(1, results.Count(r => r));

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.OutboxMessages.AsNoTracking().SingleAsync(m => m.Id == outboxId);
            Assert.Equal(OutboxStatus.Sent, row.Status);
            Assert.NotNull(row.ProcessedAt);
        }
    }

    private sealed record NotificationBody(Guid Id, string Message, string Type, bool IsRead, Guid? RelatedTaskId, DateTime CreatedAt);
    private sealed record IdOnly(Guid Id);

    private static async Task<Guid> CreateTaskAsync(HttpClient client, Guid teamId, string title, Guid? assignedToId)
    {
        var response = await client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", dueDate = (DateTime?)null, assignedToId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;
    }

    private async Task MakeDueNowAsync(Guid outboxMessageId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.OutboxMessages
            .Where(m => m.Id == outboxMessageId)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.NextAttemptAt, DateTime.UtcNow.AddMinutes(-1)));
    }

    private HubConnection BuildConnection(string token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/notifications"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
}
