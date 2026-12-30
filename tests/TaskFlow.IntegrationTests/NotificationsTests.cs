using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>Automatic notifications, the read API, and SignalR push inside teams.</summary>
[Collection(ApiCollection.Name)]
public sealed class NotificationsTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Assigning_creates_a_notification_for_the_assignee_not_the_actor()
    {
        var creator = await factory.RegisterAsync("Alice");
        var assignee = await factory.RegisterAsync("Bob");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 1");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);

        var taskId = await CreateTaskAsync(creator, teamId, "Test: assigned to Bob", assignee.Id);

        var n = (await NotificationsAsync(assignee)).First(x => x.Type == "TaskAssigned");
        Assert.Equal(taskId, n.RelatedTaskId);
        Assert.Equal(teamId, n.RelatedTeamId);
        Assert.Equal("Alice Tester assigned you \"Test: assigned to Bob\"", n.Message);
        Assert.False(n.IsRead);
        Assert.DoesNotContain(await NotificationsAsync(creator), x => x.Type != "Welcome");
    }

    [Fact]
    public async Task Reassigning_notifies_the_new_assignee_only()
    {
        var creator = await factory.RegisterAsync("Carol");
        var first = await factory.RegisterAsync("Dan");
        var second = await factory.RegisterAsync("Erin");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 2");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, first.Email);
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, second.Email);
        var taskId = await CreateTaskAsync(creator, teamId, "Test: reassign", first.Id);

        var response = await creator.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/assignee", new { assignedToId = second.Id });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Single(await NotificationsAsync(second), n => n.Type == "TaskAssigned");
        Assert.Single(await NotificationsAsync(first), n => n.Type == "TaskAssigned");
        Assert.DoesNotContain(await NotificationsAsync(creator), x => x.Type != "Welcome");
    }

    [Fact]
    public async Task Comment_notifies_creator_and_assignee_but_never_the_author()
    {
        var creator = await factory.RegisterAsync("Frank");
        var assignee = await factory.RegisterAsync("Grace");
        var admin = await factory.RegisterAsync("TeamAdmin");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 3");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, admin.Email, "Admin");

        var taskId = await CreateTaskAsync(creator, teamId, "Test: commented", assignee.Id);

        Assert.Equal(HttpStatusCode.OK,
            (await admin.Client.PostAsJsonAsync($"/api/tasks/{taskId}/comments", new { content = "From an admin" })).StatusCode);
        await CommentAsync(assignee, taskId, "From the assignee");

        var creators = (await NotificationsAsync(creator)).Where(x => x.Type != "Welcome").ToList();
        Assert.Equal(2, creators.Count);
        Assert.All(creators, n => Assert.Equal("CommentAdded", n.Type));
        Assert.Contains(creators, n => n.Message == "Grace Tester commented on \"Test: commented\"");

        var assignees = (await NotificationsAsync(assignee)).Where(n => n.RelatedTaskId == taskId).ToList();
        Assert.Equal(new[] { "CommentAdded", "TaskAssigned" }, assignees.Select(n => n.Type));
    }

    [Fact]
    public async Task Status_done_notifies_the_creator_and_status_changes_notify_the_assignee()
    {
        var creator = await factory.RegisterAsync("Ivan");
        var assignee = await factory.RegisterAsync("Judy");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 4");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);
        var taskId = await CreateTaskAsync(creator, teamId, "Test: completed", assignee.Id);

        await PatchStatusAsync(assignee, taskId, "Done");
        var creators = (await NotificationsAsync(creator)).Where(x => x.Type != "Welcome").ToList();
        Assert.Equal("TaskCompleted", Assert.Single(creators).Type);
        Assert.Equal("Judy Tester marked \"Test: completed\" as done", creators[0].Message);

        await PatchStatusAsync(creator, taskId, "InProgress");
        var latest = (await NotificationsAsync(assignee))[0];
        Assert.Equal("TaskUpdated", latest.Type);
        Assert.Equal("Ivan Tester moved \"Test: completed\" to InProgress", latest.Message);
    }

    [Fact]
    public async Task One_notification_per_user_per_change_and_none_for_a_no_op_update()
    {
        var owner = await factory.RegisterAsync("Kim");
        var coManager = await factory.RegisterAsync("CoMgr");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Notif Team 5");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, coManager.Email, "Manager");

        var taskId = await CreateTaskAsync(owner, teamId, "Test: dedupe", owner.Id);
        Assert.DoesNotContain(await NotificationsAsync(owner), x => x.Type != "Welcome");

        var put = await coManager.Client.PutAsJsonAsync($"/api/tasks/{taskId}", new
        {
            title = "Test: dedupe (done)", description = "", priority = "Medium", status = "Done", dueDate = (DateTime?)null,
            assignedToId = owner.Id
        });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        Assert.Equal("TaskCompleted", Assert.Single(await NotificationsAsync(owner), x => x.Type != "Welcome").Type);

        var same = await coManager.Client.PutAsJsonAsync($"/api/tasks/{taskId}", new
        {
            title = "Test: dedupe (done)", description = "", priority = "Medium", status = "Done", dueDate = (DateTime?)null,
            assignedToId = owner.Id
        });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Single(await NotificationsAsync(owner), x => x.Type != "Welcome");
    }

    [Fact]
    public async Task Read_api_lists_counts_filters_and_marks_only_your_own()
    {
        var creator = await factory.RegisterAsync("Nina");
        var me = await factory.RegisterAsync("Omar");
        var someoneElse = await factory.RegisterAsync("Pia");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 6");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, me.Email);

        for (var i = 1; i <= 3; i++)
            await CreateTaskAsync(creator, teamId, $"Test: read api {i}", me.Id);

        Assert.Equal(5, await UnreadCountAsync(me)); // 1 Welcome + 1 TeamMemberAdded + 3 TaskAssigned
        var mine = await NotificationsAsync(me);
        Assert.Equal(5, mine.Count);

        var page2 = await ReadAsync<Page>(await me.Client.GetAsync("/api/notifications?page=2&pageSize=2"));
        Assert.Equal(5, page2.TotalCount);
        Assert.Equal(2, page2.Items.Count);

        var marked = await ReadAsync<NotificationBody>(await me.Client.PatchAsync($"/api/notifications/{mine[0].Id}/read", null));
        Assert.True(marked.IsRead);
        Assert.Equal(4, await UnreadCountAsync(me));

        await (await someoneElse.Client.PatchAsync($"/api/notifications/{mine[1].Id}/read", null))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "NotFound", "Notification not found");
        Assert.Single(await NotificationsAsync(someoneElse), n => n.Type == "Welcome");

        Assert.Equal(4, await ReadAsync<int>(await me.Client.PostAsync("/api/notifications/read-all", null)));
        Assert.Equal(0, await UnreadCountAsync(me));
    }

    [Fact]
    public async Task New_registered_user_receives_a_welcome_notification()
    {
        var user = await factory.RegisterAsync("WelcomeUser");

        var notifications = await NotificationsAsync(user);
        var welcome = Assert.Single(notifications);
        Assert.Equal("Welcome", welcome.Type);
        Assert.False(welcome.IsRead);
        Assert.Contains("Taskaty", welcome.Message);
        Assert.Contains("tour", welcome.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deleting_a_task_keeps_its_notifications_without_the_link()
    {
        var creator = await factory.RegisterAsync("Rita");
        var assignee = await factory.RegisterAsync("Sven");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 7");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);
        var taskId = await CreateTaskAsync(creator, teamId, "Test: deleted later", assignee.Id);

        Assert.Equal(HttpStatusCode.OK, (await creator.Client.DeleteAsync($"/api/tasks/{taskId}")).StatusCode);

        var n = (await NotificationsAsync(assignee)).First(x => x.Type == "TaskAssigned");
        Assert.Null(n.RelatedTaskId);
        Assert.Equal(teamId, n.RelatedTeamId);
    }

    [Fact]
    public async Task Assignee_receives_the_notification_over_SignalR_and_the_actor_does_not()
    {
        var creator = await factory.RegisterAsync("Tara");
        var assignee = await factory.RegisterAsync("Uma");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Notif Team 8");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);

        var received = new TaskCompletionSource<NotificationBody>(TaskCreationOptions.RunContinuationsAsynchronously);
        var actorReceived = 0;
        await using var assigneeHub = await ConnectAsync(assignee.Token);
        await using var creatorHub = await ConnectAsync(creator.Token);
        assigneeHub.On<NotificationBody>("ReceiveNotification", n =>
        {
            if (n.Type == "TaskAssigned")
                received.TrySetResult(n);
        });
        creatorHub.On<NotificationBody>("ReceiveNotification", _ => Interlocked.Increment(ref actorReceived));

        var taskId = await CreateTaskAsync(creator, teamId, "Test: pushed", assignee.Id);

        var pushed = await received.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.Equal("TaskAssigned", pushed.Type);
        Assert.Equal(taskId, pushed.RelatedTaskId);
        Assert.Equal(teamId, pushed.RelatedTeamId);
        Assert.False(pushed.IsRead);

        await Task.Delay(TimeSpan.FromSeconds(1));
        Assert.Equal(0, actorReceived);
    }

    [Fact]
    public async Task Hub_rejects_connections_without_a_token()
    {
        var connection = BuildConnection(token: null);
        await Assert.ThrowsAnyAsync<Exception>(() => connection.StartAsync());
        await connection.DisposeAsync();
    }

    private sealed record NotificationBody(Guid Id, string Message, string Type, bool IsRead, Guid? RelatedTaskId,
        Guid? RelatedTeamId, DateTime CreatedAt);

    private sealed record Page(List<NotificationBody> Items, int PageNumber, int PageSize, int TotalCount, int TotalPages);

    private sealed record IdOnly(Guid Id);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }

    private static async Task<Guid> CreateTaskAsync(TestUser creator, Guid teamId, string title, Guid? assignedToId) =>
        (await ReadAsync<IdOnly>(await creator.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", assignedToId }))).Id;

    private static async Task CommentAsync(TestUser author, Guid taskId, string content) =>
        await ReadAsync<IdOnly>(await author.Client.PostAsJsonAsync($"/api/tasks/{taskId}/comments", new { content }));

    private static async Task PatchStatusAsync(TestUser user, Guid taskId, string status) =>
        await ReadAsync<IdOnly>(await user.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/status", new { status }));

    private static async Task<List<NotificationBody>> NotificationsAsync(TestUser user, string query = "") =>
        (await ReadAsync<Page>(await user.Client.GetAsync($"/api/notifications{query}"))).Items;

    private static async Task<int> UnreadCountAsync(TestUser user) =>
        await ReadAsync<int>(await user.Client.GetAsync("/api/notifications/unread-count"));

    private HubConnection BuildConnection(string? token) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/notifications"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (token is not null)
                    options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

    private async Task<HubConnection> ConnectAsync(string token)
    {
        var connection = BuildConnection(token);
        await connection.StartAsync();
        return connection;
    }
}
