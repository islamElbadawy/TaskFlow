using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>Board order strictly isolated per team: PATCH /api/tasks/{id}/move and GET /api/teams/{teamId}/tasks?sort=position.</summary>
[Collection(ApiCollection.Name)]
public sealed class TaskPositionTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Reorder_and_move_across_columns_are_renumbered_from_zero_per_team()
    {
        var owner = await factory.RegisterAsync("Ada");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Board Team 1");
        var otherTeamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Board Team Other");
        var otherTask = await CreateTaskAsync(owner, otherTeamId, "Other team task");

        var a = await CreateTaskAsync(owner, teamId, "Test: a");
        var b = await CreateTaskAsync(owner, teamId, "Test: b");
        var c = await CreateTaskAsync(owner, teamId, "Test: c");

        var moved = await ReadTaskAsync(await MoveAsync(owner, c, "Todo", a));
        Assert.Equal(0, moved.Position);
        Assert.Equal([c, a, b], await InPositionOrderAsync(owner, a, b, c));
        await AssertColumnIsNumberedFromZeroAsync(teamId, TaskItemStatus.Todo);

        // Moving a task before a task from a DIFFERENT team is rejected (400).
        await (await MoveAsync(owner, a, "Todo", otherTask))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation", "beforeTaskId must be a task in the Todo column");

        // Move across columns closes the hole in Todo and numbers InProgress 0..n-1.
        await ReadTaskAsync(await MoveAsync(owner, a, "InProgress", null));
        await AssertColumnIsNumberedFromZeroAsync(teamId, TaskItemStatus.Todo);
        await AssertColumnIsNumberedFromZeroAsync(teamId, TaskItemStatus.InProgress);
        Assert.Equal(0, (await GetTaskAsync(owner, otherTask)).Position);
    }

    [Fact]
    public async Task Only_creator_assignee_team_manager_or_admin_may_move_a_task()
    {
        var creator = await factory.RegisterAsync("Gus");
        var assignee = await factory.RegisterAsync("Hedy");
        var member = await factory.RegisterAsync("Igor");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Move Auth Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email, "Member");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, member.Email, "Member");

        var task = await CreateTaskAsync(creator, teamId, "Test: who may move", assignee.Id);

        await (await MoveAsync(member, task, "InProgress", null)).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        Assert.Equal("InProgress", (await ReadTaskAsync(await MoveAsync(assignee, task, "InProgress", null))).Status);
    }

    [Fact]
    public async Task sort_position_lists_by_status_then_position_inside_the_team()
    {
        var owner = await factory.RegisterAsync("Nora");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Sort Team");
        var todo = await CreateTaskAsync(owner, teamId, "Test: sorted todo");
        await ReadTaskAsync(await MoveAsync(owner, await CreateTaskAsync(owner, teamId, "Test: sorted done"), "Done", null));

        var page = await ReadAsync<TaskPage>(await owner.Client.GetAsync($"/api/teams/{teamId}/tasks?sort=position&pageSize=100"));

        var statusRank = new Dictionary<string, int> { ["Todo"] = 0, ["InProgress"] = 1, ["Done"] = 2 };
        var keys = page.Items.Select(t => (statusRank[t.Status], t.Position)).ToList();
        Assert.Equal(keys.Order().ToList(), keys);
        Assert.Contains(page.Items, t => t.Id == todo);
    }

    private sealed record TaskBody(Guid Id, string Title, string Status, int Position, Guid? AssignedToId);
    private sealed record TaskListItem(Guid Id, string Status, int Position, DateTime CreatedAt);
    private sealed record TaskPage(List<TaskListItem> Items);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }

    private static Task<TaskBody> ReadTaskAsync(HttpResponseMessage response) => ReadAsync<TaskBody>(response);

    private static async Task<Guid> CreateTaskAsync(TestUser creator, Guid teamId, string title, Guid? assignedToId = null) =>
        (await ReadTaskAsync(await creator.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", assignedToId }))).Id;

    private static Task<HttpResponseMessage> MoveAsync(TestUser user, Guid taskId, string status, Guid? beforeTaskId) =>
        user.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/move", new { status, beforeTaskId });

    private static async Task<TaskBody> GetTaskAsync(TestUser user, Guid taskId) =>
        await ReadTaskAsync(await user.Client.GetAsync($"/api/tasks/{taskId}"));

    private static async Task<Guid[]> InPositionOrderAsync(TestUser user, params Guid[] taskIds)
    {
        var tasks = new List<TaskBody>();
        foreach (var id in taskIds)
            tasks.Add(await GetTaskAsync(user, id));
        return tasks.OrderBy(t => t.Position).Select(t => t.Id).ToArray();
    }

    private async Task AssertColumnIsNumberedFromZeroAsync(Guid teamId, TaskItemStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var positions = await db.Tasks.Where(t => t.TeamId == teamId && t.Status == status)
            .OrderBy(t => t.Position).Select(t => t.Position).ToListAsync();
        Assert.Equal(Enumerable.Range(0, positions.Count), positions);
    }
}
