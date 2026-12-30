using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Common.Reminders;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>Deadline reminders run through <see cref="DeadlineReminderService"/> (no global-admin HTTP endpoint).</summary>
[Collection(ApiCollection.Name)]
public sealed class DeadlineReminderTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Task_due_soon_gets_one_reminder_notification_and_email()
    {
        var owner = await factory.RegisterAsync("RemOwner");
        var assignee = await factory.RegisterAsync("Remy");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Reminder Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, assignee.Email);

        var due = DateTime.UtcNow.AddHours(3);
        var taskId = await CreateTaskAsync(owner.Client, teamId, "Test: due soon", assignee.Id, due);

        Assert.Contains(taskId, await RunRemindersAsync());

        var reminder = Assert.Single(await RemindersAsync(assignee));
        Assert.Equal(taskId, reminder.RelatedTaskId);
        Assert.Equal(teamId, reminder.RelatedTeamId);
        Assert.Equal("\"Test: due soon\" is due in 2 hours", reminder.Message);
        Assert.False(reminder.IsRead);

        var email = Assert.Single(ReminderEmails(assignee));
        Assert.Equal($"Reminder: \"Test: due soon\" is due {due.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} UTC",
            email.Subject);
        Assert.Equal("Remy Tester", email.ToName);
        Assert.Contains("\"Test: due soon\" is due in 2 hours", email.TextBody);

        Assert.DoesNotContain(taskId, await RunRemindersAsync());
        Assert.Single(await RemindersAsync(assignee));
        Assert.Single(ReminderEmails(assignee));
    }

    [Fact]
    public async Task Done_unassigned_far_off_overdue_and_inactive_assignee_tasks_get_no_reminder()
    {
        var owner = await factory.RegisterAsync("NoraOwner");
        var assignee = await factory.RegisterAsync("Nora");
        var inactive = await factory.RegisterAsync("Ines");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Filter Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, assignee.Email);
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, inactive.Email);

        var soon = DateTime.UtcNow.AddHours(3);
        var done = await CreateTaskAsync(owner.Client, teamId, "Test: already done", assignee.Id, soon);
        await ReadAsync<IdOnly>(await owner.Client.PatchAsJsonAsync($"/api/tasks/{done}/status", new { status = "Done" }));
        var unassigned = await CreateTaskAsync(owner.Client, teamId, "Test: unassigned", null, soon);
        var farOff = await CreateTaskAsync(owner.Client, teamId, "Test: due in 3 days", assignee.Id, DateTime.UtcNow.AddDays(3));
        var overdue = await CreateTaskAsync(owner.Client, teamId, "Test: overdue", assignee.Id, DateTime.UtcNow.AddHours(-1));
        var inactiveTask = await CreateTaskAsync(owner.Client, teamId, "Test: inactive assignee", inactive.Id, soon);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Users.Where(u => u.Id == inactive.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false));
        }

        var reminded = await RunRemindersAsync();

        Assert.DoesNotContain(done, reminded);
        Assert.DoesNotContain(unassigned, reminded);
        Assert.DoesNotContain(farOff, reminded);
        Assert.DoesNotContain(overdue, reminded);
        Assert.DoesNotContain(inactiveTask, reminded);
        Assert.Empty(await RemindersAsync(assignee));
        Assert.Empty(ReminderEmails(assignee));
        Assert.Empty(ReminderEmails(inactive));
    }

    [Fact]
    public async Task A_new_due_date_or_a_new_assignee_gets_a_new_reminder()
    {
        var owner = await factory.RegisterAsync("ReschedOwner");
        var first = await factory.RegisterAsync("Fern");
        var second = await factory.RegisterAsync("Gus");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Resched Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, first.Email);
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, second.Email);

        var taskId = await CreateTaskAsync(owner.Client, teamId, "Test: rescheduled", first.Id, DateTime.UtcNow.AddHours(3));
        Assert.Contains(taskId, await RunRemindersAsync());

        await BackdateRemindersAsync(taskId, hours: 22);
        Assert.Contains(taskId, await RunRemindersAsync());
        Assert.Equal(2, (await RemindersAsync(first)).Count);

        await ReadAsync<IdOnly>(await owner.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/assignee", new { assignedToId = second.Id }));
        Assert.Contains(taskId, await RunRemindersAsync());
        Assert.DoesNotContain(taskId, await RunRemindersAsync());
        Assert.Single(await RemindersAsync(second));
        Assert.Equal(2, (await RemindersAsync(first)).Count);
    }

    [Fact]
    public async Task Advisory_lock_prevents_concurrent_runs_from_sending_duplicate_reminders()
    {
        var owner = await factory.RegisterAsync("LockOwner");
        var assignee = await factory.RegisterAsync("Lockee");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Lock Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, assignee.Email);

        var task1 = await CreateTaskAsync(owner.Client, teamId, "Test: lock held", assignee.Id, DateTime.UtcNow.AddHours(3));

        // While another holder owns the advisory lock, SendDueRemindersAsync skips cleanly.
        var distributedLock = factory.Services.GetRequiredService<TaskFlow.Application.Common.Interfaces.IDistributedLock>();
        await using (var lease = await distributedLock.TryAcquireAsync(DeadlineReminderService.LockName))
        {
            Assert.NotNull(lease);
            Assert.Empty(await RunRemindersAsync());
        }
        Assert.Empty(await RemindersAsync(assignee));
        Assert.Empty(ReminderEmails(assignee));

        // Once released, the next run processes the due task normally.
        Assert.Contains(task1, await RunRemindersAsync());
        Assert.Single(await RemindersAsync(assignee));
        Assert.Single(ReminderEmails(assignee));

        // Four concurrent runs against a new due-soon task must send exactly one reminder + one email.
        var task2 = await CreateTaskAsync(owner.Client, teamId, "Test: parallel lock", assignee.Id, DateTime.UtcNow.AddHours(3));
        var parallelResults = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => RunRemindersAsync()));
        Assert.Equal(1, parallelResults.Count(r => r.Contains(task2)));
        Assert.Equal(2, (await RemindersAsync(assignee)).Count);
        Assert.Equal(2, ReminderEmails(assignee).Count);
    }

    private sealed record NotificationBody(Guid Id, string Message, string Type, bool IsRead, Guid? RelatedTaskId,
        Guid? RelatedTeamId, DateTime CreatedAt);

    private sealed record Page(List<NotificationBody> Items, int TotalCount);

    private sealed record IdOnly(Guid Id);

    private async Task<IReadOnlyList<Guid>> RunRemindersAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<DeadlineReminderService>().SendDueRemindersAsync();
    }

    private static async Task<List<NotificationBody>> RemindersAsync(TestUser user) =>
        (await ReadAsync<Page>(await user.Client.GetAsync("/api/notifications?pageSize=100"))).Items
        .Where(n => n.Type == "DeadlineApproaching").ToList();

    private List<Application.Common.Email.EmailMessage> ReminderEmails(TestUser user) =>
        factory.Emails.SentTo(user.Email).Where(m => m.Subject.StartsWith("Reminder:", StringComparison.Ordinal)).ToList();

    private async Task BackdateRemindersAsync(Guid taskId, int hours)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Notifications
            .Where(n => n.RelatedTaskId == taskId && n.Type == NotificationType.DeadlineApproaching)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.CreatedAt, n => n.CreatedAt.AddHours(-hours)));
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }

    private static async Task<Guid> CreateTaskAsync(HttpClient creator, Guid teamId, string title, Guid? assignedToId, DateTime due) =>
        (await ReadAsync<IdOnly>(await creator.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", dueDate = due, assignedToId }))).Id;
}
