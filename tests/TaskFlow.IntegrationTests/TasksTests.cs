using System.Net;
using System.Net.Http.Json;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class TasksTests(TaskFlowApiFactory factory)
{
    private static readonly Guid CoreTeam = SeedTeams.CorePlatform;

    [Fact]
    public async Task Unknown_task_is_404_problem_details()
    {
        var client = await factory.LoginAsync(SeedUsers.User);
        await (await client.GetAsync($"/api/tasks/{Guid.NewGuid()}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound, "NotFound", "Task not found");
    }

    [Fact]
    public async Task Creating_a_task_with_an_unknown_priority_is_400_not_a_silent_default()
    {
        var client = await factory.LoginAsync(SeedUsers.Manager);
        var response = await client.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
            new { title = "Test: invalid priority", description = "", priority = "Urgent" });

        var problem = await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest);
        Assert.Contains("Priority", problem.Extensions["errors"]!.ToString());
    }

    [Fact]
    public async Task Creating_a_task_with_an_unknown_assignee_is_400()
    {
        var client = await factory.LoginAsync(SeedUsers.Manager);
        var response = await client.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
            new { title = "Test: unknown assignee", description = "", priority = "High", assignedToId = Guid.NewGuid() });

        await response.ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation", "Assigned user not found");
    }

    [Fact]
    public async Task Creating_a_task_sets_the_caller_and_team()
    {
        var client = await factory.LoginAsync(SeedUsers.Manager);
        var response = await client.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
            new { title = "Test: created by manager", description = "", priority = "low" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ApiResult<CreatedTask>>();
        Assert.Equal(CoreTeam, body!.Data!.TeamId);
        Assert.Equal(DataSeeder.UserIds.Manager, body.Data.CreatedById);
        Assert.Equal("Low", body.Data.Priority);
    }

    [Fact]
    public async Task Members_only_see_their_tasks_while_managers_and_admins_see_all_team_tasks()
    {
        var owner = await factory.RegisterAsync("ScopeOwner");
        var manager = await factory.RegisterAsync("ScopeMgr");
        var member = await factory.RegisterAsync("ScopeMem");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Scope Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, manager.Email, "Manager");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, member.Email, "Member");

        var ownerOwn = await CreateTaskAsync(owner.Client, teamId, "Scope: owner own");
        var ownerToMem = await CreateTaskAsync(owner.Client, teamId, "Scope: owner to mem", assignedToId: member.Id);
        var managerOwn = await CreateTaskAsync(manager.Client, teamId, "Scope: manager own");

        var memberList = await ListTaskIdsAsync(member.Client, teamId, "search=Scope:");
        Assert.Contains(ownerToMem, memberList);
        Assert.DoesNotContain(ownerOwn, memberList);
        Assert.DoesNotContain(managerOwn, memberList);

        var managerList = await ListTaskIdsAsync(manager.Client, teamId, "search=Scope:");
        Assert.Contains(ownerOwn, managerList);
        Assert.Contains(ownerToMem, managerList);
        Assert.Contains(managerOwn, managerList);

        var ownerList = await ListTaskIdsAsync(owner.Client, teamId, "search=Scope:");
        Assert.Equal(managerList, ownerList);
    }

    [Fact]
    public async Task Member_cannot_filter_by_assignee_403_while_manager_and_admin_can()
    {
        var owner = await factory.LoginAsync(SeedUsers.Admin);
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var member = await factory.LoginAsync(SeedUsers.User);
        var targetId = DataSeeder.UserIds.User;

        await (await member.GetAsync($"/api/teams/{CoreTeam}/tasks?assignedToId={targetId}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await member.GetAsync($"/api/teams/{CoreTeam}/tasks?unassigned=true"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        Assert.Equal(HttpStatusCode.OK, (await manager.GetAsync($"/api/teams/{CoreTeam}/tasks?assignedToId={targetId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/teams/{CoreTeam}/tasks?unassigned=true")).StatusCode);
    }

    [Fact]
    public async Task Member_cannot_create_a_task_403_while_manager_and_admin_can()
    {
        var member = await factory.LoginAsync(SeedUsers.User);
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var admin = await factory.LoginAsync(SeedUsers.Admin);

        Assert.Equal(HttpStatusCode.Forbidden,
            (await member.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
                new { title = "Test: blocked", description = "", priority = "Medium" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK,
            (await manager.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
                new { title = "Test: manager ok", description = "", priority = "Medium" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK,
            (await admin.PostAsJsonAsync($"/api/teams/{CoreTeam}/tasks",
                new { title = "Test: admin ok", description = "", priority = "Medium" })).StatusCode);
    }

    private static async Task<Guid> CreateTaskAsync(HttpClient client, Guid teamId, string title, Guid? assignedToId = null)
    {
        var response = await client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", assignedToId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<CreatedTask>>())!.Data!.Id;
    }

    private static async Task<HashSet<Guid>> ListTaskIdsAsync(HttpClient client, Guid teamId, string query)
    {
        var response = await client.GetAsync($"/api/teams/{teamId}/tasks?pageSize=100&{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = (await response.Content.ReadFromJsonAsync<ApiResult<TaskPage>>())!.Data!;
        return page.Items.Select(t => t.Id).ToHashSet();
    }

    private sealed record CreatedTask(Guid Id, Guid TeamId, string Title, string Priority, Guid CreatedById);
    private sealed record TaskPage(List<TaskItemId> Items);
    private sealed record TaskItemId(Guid Id);
}
