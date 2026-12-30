using System.Net;
using System.Net.Http.Json;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class UsersTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task A_user_cannot_update_or_delete_another_user_403()
    {
        var client = await factory.LoginAsync(SeedUsers.User);

        await (await client.PutAsJsonAsync($"/api/users/{DataSeeder.UserIds.Admin}",
            new { firstName = "Hacked", lastName = "Admin", email = SeedUsers.Admin }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Forbidden");

        await (await client.DeleteAsync($"/api/users/{DataSeeder.UserIds.Manager}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Forbidden");
    }

    [Fact]
    public async Task A_user_can_update_their_own_profile()
    {
        var user = await factory.RegisterAsync("Before");

        var response = await user.Client.PutAsJsonAsync($"/api/users/{user.Id}",
            new { firstName = "After", lastName = "Tester", email = user.Email });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<ApiResult<UserData>>())!.Data!;
        Assert.Equal("After", updated.FirstName);
    }

    [Fact]
    public async Task Deleting_own_account_while_last_active_team_admin_is_409()
    {
        var user = await factory.RegisterAsync("SoleOwner");
        await TaskFlowApiFactory.CreateTeamAsync(user.Client, "Owned Team");

        var response = await user.Client.DeleteAsync($"/api/users/{user.Id}");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Conflict",
            "Cannot delete account while you are the last active Admin of a team");
    }

    [Fact]
    public async Task Deleting_own_account_with_created_tasks_is_409()
    {
        var user = await factory.RegisterAsync("TaskAuthor");
        var coAdmin = await factory.RegisterAsync("CoAdmin");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(user.Client, "Shared Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(user.Client, teamId, coAdmin.Email, "Admin");

        var created = await user.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title = "Keep me", description = "", priority = "Low" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);

        var response = await user.Client.DeleteAsync($"/api/users/{user.Id}");

        await response.ShouldBeProblemAsync(HttpStatusCode.Conflict, "Conflict", "Cannot delete user with created tasks");
    }
}
