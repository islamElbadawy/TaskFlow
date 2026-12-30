using System.Net;
using System.Net.Http.Json;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>GET /api/dashboard (personal multi-team dashboard) and GET /api/teams/{teamId}/dashboard.</summary>
[Collection(ApiCollection.Name)]
public sealed class DashboardTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Requires_a_token()
    {
        var response = await factory.CreateAnonymousClient().GetAsync("/api/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task New_user_has_no_teams_and_an_empty_personal_section()
    {
        var user = await factory.RegisterAsync("Nora");

        var dashboard = await DashboardAsync(user.Client);

        Assert.Empty(dashboard.Teams);
        Assert.Equal(new StatusCounts(0, 0, 0, 0), dashboard.MyAssignedTasks);
        Assert.Equal(0, dashboard.MyOpenCreatedTasks);
        Assert.Equal(0, dashboard.OverdueTasks);
        Assert.Equal(0, dashboard.DueSoonTasks);
        Assert.Equal(1, dashboard.UnreadNotifications); // Welcome notification
        Assert.Empty(dashboard.RecentTasks);
    }

    [Fact]
    public async Task Seeded_user_sees_both_teams_with_their_respective_roles()
    {
        var client = await factory.LoginAsync(SeedUsers.User);

        var dashboard = await DashboardAsync(client);

        Assert.Contains(dashboard.Teams, t => t.Id == SeedTeams.CorePlatform && t.MyRole == "Member");
        Assert.Contains(dashboard.Teams, t => t.Id == SeedTeams.MobileApp && t.MyRole == "Manager");
        Assert.True(dashboard.OverdueTasks >= 1);
        Assert.True(dashboard.MyAssignedTasks.Todo >= 1);
        Assert.True(dashboard.MyAssignedTasks.InProgress >= 1);
    }

    [Fact]
    public async Task Team_dashboard_and_personal_dashboard_reflect_created_and_assigned_tasks()
    {
        var alice = await factory.RegisterAsync("Alma");
        var bob = await factory.RegisterAsync("Boris");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(alice.Client, "Alma Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(alice.Client, teamId, bob.Email, "Member");

        var mine = await CreateTaskAsync(alice, teamId, "Alma's own", assignedToId: alice.Id, due: DateTime.UtcNow.AddDays(-1));
        var forBob = await CreateTaskAsync(alice, teamId, "For Boris", assignedToId: bob.Id, due: DateTime.UtcNow.AddDays(3));
        var finished = await CreateTaskAsync(alice, teamId, "Finished");
        await PatchStatusAsync(alice, finished, "Done");
        await PatchStatusAsync(bob, forBob, "InProgress");

        var alices = await DashboardAsync(alice.Client);
        var aliceTeamSummary = Assert.Single(alices.Teams);
        Assert.Equal(teamId, aliceTeamSummary.Id);
        Assert.Equal("Admin", aliceTeamSummary.MyRole);
        Assert.Equal(new StatusCounts(3, 1, 1, 1), aliceTeamSummary.Tasks);
        Assert.Equal(1, aliceTeamSummary.OverdueTasks);
        Assert.Equal(new StatusCounts(1, 1, 0, 0), alices.MyAssignedTasks);
        Assert.Equal(2, alices.MyOpenCreatedTasks);
        Assert.Equal(1, alices.OverdueTasks);
        Assert.Equal(1, alices.DueSoonTasks);
        Assert.Equal(new[] { forBob, finished, mine }, alices.RecentTasks.Select(t => t.Id));

        var bobs = await DashboardAsync(bob.Client);
        var bobTeamSummary = Assert.Single(bobs.Teams);
        Assert.Equal("Member", bobTeamSummary.MyRole);
        Assert.Equal(new StatusCounts(1, 0, 1, 0), bobs.MyAssignedTasks);
        Assert.Equal(0, bobs.MyOpenCreatedTasks);
        Assert.Equal(3, bobs.UnreadNotifications); // Welcome + TeamMemberAdded + TaskAssigned
        var recent = Assert.Single(bobs.RecentTasks);
        Assert.Equal(teamId, recent.TeamId);
        Assert.Equal("InProgress", recent.Status);

        var teamDash = await ReadAsync<TeamDashboard>(await alice.Client.GetAsync($"/api/teams/{teamId}/dashboard"));
        Assert.Equal(teamId, teamDash.Team.Id);
        Assert.Equal(new StatusCounts(3, 1, 1, 1), teamDash.Tasks);
    }

    [Fact]
    public async Task Recent_tasks_are_the_five_most_recently_updated_across_teams()
    {
        var user = await factory.RegisterAsync("Rita");
        var teamA = await TaskFlowApiFactory.CreateTeamAsync(user.Client, "Rita A");
        var teamB = await TaskFlowApiFactory.CreateTeamAsync(user.Client, "Rita B");
        var ids = new List<Guid>();
        for (var i = 1; i <= 6; i++)
            ids.Add(await CreateTaskAsync(user, i % 2 == 0 ? teamA : teamB, $"Test: recent {i}"));
        await PatchStatusAsync(user, ids[0], "InProgress");

        var dashboard = await DashboardAsync(user.Client);

        Assert.Equal(new[] { ids[0], ids[5], ids[4], ids[3], ids[2] }, dashboard.RecentTasks.Select(t => t.Id));
        Assert.Equal(6, dashboard.MyOpenCreatedTasks);
    }

    private sealed record StatusCounts(int Total, int Todo, int InProgress, int Done);

    private sealed record TeamSummary(Guid Id, string Name, string MyRole, int MemberCount, StatusCounts Tasks, int OverdueTasks);

    private sealed record TeamDetail(Guid Id, string Name, string MyRole);

    private sealed record RecentTask(Guid Id, Guid TeamId, string TeamName, string Title, string Status, bool IsOverdue);

    private sealed record Dashboard(List<TeamSummary> Teams, StatusCounts MyAssignedTasks, int MyOpenCreatedTasks,
        int OverdueTasks, int DueSoonTasks, int UnreadNotifications, List<RecentTask> RecentTasks);

    private sealed record TeamDashboard(TeamDetail Team, StatusCounts Tasks, int OverdueTasks, int DueSoonTasks,
        StatusCounts MyAssignedTasks, int MyOpenCreatedTasks, List<RecentTask> RecentTasks);

    private sealed record IdOnly(Guid Id);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }

    private static async Task<Dashboard> DashboardAsync(HttpClient client) =>
        await ReadAsync<Dashboard>(await client.GetAsync("/api/dashboard"));

    private static async Task<Guid> CreateTaskAsync(TestUser creator, Guid teamId, string title,
        Guid? assignedToId = null, DateTime? due = null) =>
        (await ReadAsync<IdOnly>(await creator.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", dueDate = due, assignedToId }))).Id;

    private static async Task PatchStatusAsync(TestUser user, Guid taskId, string status) =>
        await ReadAsync<IdOnly>(await user.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/status", new { status }));
}
