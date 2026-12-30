using System.Net;
using System.Net.Http.Json;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class TeamsTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Creating_a_team_makes_the_creator_admin_and_lists_only_own_teams()
    {
        var alice = await factory.RegisterAsync("Alice");
        var bob = await factory.RegisterAsync("Bob");

        var team = await ReadAsync<TeamDetail>(await alice.Client.PostAsJsonAsync("/api/teams",
            new { name = "Alpha Squad", description = "Ships alpha features" }));

        Assert.Equal("Alpha Squad", team.Name);
        Assert.Equal("Admin", team.MyRole);
        Assert.Equal(1, team.MemberCount);
        Assert.Equal(alice.Id, team.CreatedByUserId);

        var aliceTeams = await ReadAsync<List<TeamSummary>>(await alice.Client.GetAsync("/api/teams"));
        Assert.Contains(aliceTeams, t => t.Id == team.Id && t.MyRole == "Admin" && t.MemberCount == 1);

        var bobTeams = await ReadAsync<List<TeamSummary>>(await bob.Client.GetAsync("/api/teams"));
        Assert.DoesNotContain(bobTeams, t => t.Id == team.Id);
    }

    [Fact]
    public async Task Only_team_admin_can_update_or_delete_team()
    {
        var admin = await factory.RegisterAsync("Owner");
        var manager = await factory.RegisterAsync("Mgr");
        var member = await factory.RegisterAsync("Mem");
        var outsider = await factory.RegisterAsync("Out");

        var teamId = await TaskFlowApiFactory.CreateTeamAsync(admin.Client, "Beta Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(admin.Client, teamId, manager.Email, "Manager");
        await TaskFlowApiFactory.AddTeamMemberAsync(admin.Client, teamId, member.Email, "Member");

        foreach (var client in new[] { manager.Client, member.Client, outsider.Client })
        {
            await (await client.PutAsJsonAsync($"/api/teams/{teamId}",
                new { name = "Hijacked", description = "" }))
                .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
            await (await client.DeleteAsync($"/api/teams/{teamId}"))
                .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        }

        var updated = await ReadAsync<TeamDetail>(await admin.Client.PutAsJsonAsync($"/api/teams/{teamId}",
            new { name = "Beta Renamed", description = "Updated" }));
        Assert.Equal("Beta Renamed", updated.Name);

        Assert.Equal(HttpStatusCode.OK, (await admin.Client.DeleteAsync($"/api/teams/{teamId}")).StatusCode);
        await (await admin.Client.GetAsync($"/api/teams/{teamId}"))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Member_management_handles_add_duplicate_inactive_unknown_and_notifications()
    {
        var admin = await factory.RegisterAsync("Lead");
        var invitee = await factory.RegisterAsync("Joiner");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(admin.Client, "Gamma");

        // Unknown email -> 404
        await (await admin.Client.PostAsJsonAsync($"/api/teams/{teamId}/members",
            new { email = "nobody@taskflow.test", role = "Member" }))
            .ShouldBeProblemAsync(HttpStatusCode.NotFound);

        // Inactive user -> 400
        await (await admin.Client.PostAsJsonAsync($"/api/teams/{teamId}/members",
            new { email = SeedUsers.Inactive, role = "Member" }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        // Valid add -> 200 + notification
        var added = await ReadAsync<TeamMember>(await admin.Client.PostAsJsonAsync($"/api/teams/{teamId}/members",
            new { email = invitee.Email.ToUpperInvariant(), role = "Manager" }));
        Assert.Equal(invitee.Id, added.UserId);
        Assert.Equal("Manager", added.Role);

        var notes = await ReadAsync<Page<NotificationItem>>(await invitee.Client.GetAsync("/api/notifications"));
        Assert.Contains(notes.Items, n => n.Type == "TeamMemberAdded" && n.RelatedTeamId == teamId);

        // Duplicate -> 409
        await (await admin.Client.PostAsJsonAsync($"/api/teams/{teamId}/members",
            new { email = invitee.Email, role = "Member" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);

        // Role change -> 200 + notification
        var promoted = await ReadAsync<TeamMember>(await admin.Client.PutAsJsonAsync(
            $"/api/teams/{teamId}/members/{invitee.Id}/role", new { role = "Admin" }));
        Assert.Equal("Admin", promoted.Role);

        notes = await ReadAsync<Page<NotificationItem>>(await invitee.Client.GetAsync("/api/notifications"));
        Assert.Contains(notes.Items, n => n.Type == "TeamRoleChanged" && n.RelatedTeamId == teamId);
    }

    [Fact]
    public async Task Last_active_team_admin_cannot_be_demoted_removed_or_leave()
    {
        var admin = await factory.RegisterAsync("SoleAdmin");
        var member = await factory.RegisterAsync("Regular");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(admin.Client, "Solo Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(admin.Client, teamId, member.Email, "Member");

        await (await admin.Client.PutAsJsonAsync($"/api/teams/{teamId}/members/{admin.Id}/role", new { role = "Manager" }))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);
        await (await admin.Client.DeleteAsync($"/api/teams/{teamId}/members/{admin.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);

        // Promote member to Admin; now the original Admin can demote/leave safely.
        await ReadAsync<TeamMember>(await admin.Client.PutAsJsonAsync(
            $"/api/teams/{teamId}/members/{member.Id}/role", new { role = "Admin" }));
        Assert.Equal(HttpStatusCode.OK,
            (await admin.Client.DeleteAsync($"/api/teams/{teamId}/members/{admin.Id}")).StatusCode);

        await (await admin.Client.GetAsync($"/api/teams/{teamId}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Removing_a_member_unassigns_their_open_tasks_in_that_team()
    {
        var admin = await factory.RegisterAsync("OwnerRem");
        var member = await factory.RegisterAsync("Leaving");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(admin.Client, "Cleanup Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(admin.Client, teamId, member.Email, "Member");

        var openTask = await ReadAsync<TaskItemData>(await admin.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title = "Open task", description = "", priority = "Medium", assignedToId = member.Id }));

        Assert.Equal(HttpStatusCode.OK,
            (await member.Client.DeleteAsync($"/api/teams/{teamId}/members/{member.Id}")).StatusCode);

        var reloaded = await ReadAsync<TaskItemData>(await admin.Client.GetAsync($"/api/tasks/{openTask.Id}"));
        Assert.Null(reloaded.AssignedToId);
    }

    [Fact]
    public async Task Same_user_has_different_permissions_in_different_teams()
    {
        var user = await factory.RegisterAsync("DualRole");
        var teamBOwner = await factory.RegisterAsync("OwnerB");

        var teamA = await TaskFlowApiFactory.CreateTeamAsync(user.Client, "Team A (Admin)");
        var teamB = await TaskFlowApiFactory.CreateTeamAsync(teamBOwner.Client, "Team B (Member)");
        await TaskFlowApiFactory.AddTeamMemberAsync(teamBOwner.Client, teamB, user.Email, "Member");

        // In Team A (Admin): can create task and add members.
        var createdInA = await user.Client.PostAsJsonAsync($"/api/teams/{teamA}/tasks",
            new { title = "Task in A", description = "", priority = "High" });
        Assert.Equal(HttpStatusCode.OK, createdInA.StatusCode);

        // In Team B (Member): cannot create tasks, filter by assignee, or add members.
        await (await user.Client.PostAsJsonAsync($"/api/teams/{teamB}/tasks",
            new { title = "Blocked in B", description = "", priority = "High" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.GetAsync($"/api/teams/{teamB}/tasks?unassigned=true"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.PostAsJsonAsync($"/api/teams/{teamB}/members",
            new { email = SeedUsers.User, role = "Member" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        // Cross-team assignment: cannot assign Team B owner (not in Team A) to Team A's task.
        await (await user.Client.PostAsJsonAsync($"/api/teams/{teamA}/tasks",
            new { title = "Invalid cross-team", description = "", priority = "Medium", assignedToId = teamBOwner.Id }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation", "Assigned user is not a member of this team");
    }

    [Fact]
    public async Task Non_member_is_isolated_from_another_teams_tasks_and_members()
    {
        var ownerA = await factory.RegisterAsync("IsoA");
        var outsider = await factory.RegisterAsync("IsoOut");
        var teamA = await TaskFlowApiFactory.CreateTeamAsync(ownerA.Client, "Secret Team");
        var task = await ReadAsync<TaskItemData>(await ownerA.Client.PostAsJsonAsync($"/api/teams/{teamA}/tasks",
            new { title = "Confidential", description = "", priority = "High" }));

        await (await outsider.Client.GetAsync($"/api/teams/{teamA}")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetAsync($"/api/teams/{teamA}/members")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetAsync($"/api/teams/{teamA}/dashboard")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetAsync($"/api/teams/{teamA}/tasks")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetAsync($"/api/tasks/{task.Id}")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.GetAsync($"/api/tasks/{task.Id}/comments")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await outsider.Client.PostAsJsonAsync($"/api/tasks/{task.Id}/comments", new { content = "Nope" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    // ---- helpers ----

    private sealed record TeamSummary(Guid Id, string Name, string MyRole, int MemberCount);
    private sealed record TeamDetail(Guid Id, string Name, string Description, Guid? CreatedByUserId, string MyRole, int MemberCount);
    private sealed record TeamMember(Guid UserId, string Email, string Role);
    private sealed record TaskItemData(Guid Id, Guid TeamId, Guid? AssignedToId);
    private sealed record NotificationItem(Guid Id, string Type, Guid? RelatedTeamId, Guid? RelatedTaskId);
    private sealed record Page<T>(List<T> Items);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }
}
