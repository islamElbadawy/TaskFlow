using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Domain.Entities;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>PUT/PATCH/DELETE on tasks inside teams.</summary>
[Collection(ApiCollection.Name)]
public sealed class TaskLifecycleTests(TaskFlowApiFactory factory)
{
    private static readonly Guid CoreTeam = SeedTeams.CorePlatform;
    private static readonly Guid ManagerId = DataSeeder.UserIds.Manager;
    private static readonly Guid UserId = DataSeeder.UserIds.User;
    private static readonly Guid User2Id = DataSeeder.UserIds.User2;
    private static readonly Guid InactiveId = DataSeeder.UserIds.Inactive;

    [Fact]
    public async Task Creator_can_update_every_field_and_GET_shows_it()
    {
        var creator = await factory.RegisterAsync("Creator");
        var assignee = await factory.RegisterAsync("Sam");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Lifecycle Team 1");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, assignee.Email);
        var task = await CreateTaskAsync(creator.Client, teamId, "Test: creator updates");
        var due = new DateTime(2030, 1, 15, 12, 0, 0, DateTimeKind.Utc);

        var updated = await ReadTaskAsync(await creator.Client.PutAsJsonAsync($"/api/tasks/{task.Id}", new
        {
            title = "Test: creator updated",
            description = "new description",
            priority = "high",
            status = "InProgress",
            dueDate = due,
            assignedToId = assignee.Id
        }));

        Assert.Equal("Test: creator updated", updated.Title);
        Assert.Equal("High", updated.Priority);
        Assert.Equal("InProgress", updated.Status);
        Assert.Equal(assignee.Id, updated.AssignedToId);
        Assert.NotNull(updated.UpdatedAt);
    }

    [Fact]
    public async Task Team_manager_and_admin_can_update_a_task_they_did_not_create()
    {
        var creator = await factory.RegisterAsync("Origin");
        var mgr = await factory.RegisterAsync("Mgr");
        var adm = await factory.RegisterAsync("Adm");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(creator.Client, "Lifecycle Team 2");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, mgr.Email, "Manager");
        await TaskFlowApiFactory.AddTeamMemberAsync(creator.Client, teamId, adm.Email, "Admin");
        var task = await CreateTaskAsync(creator.Client, teamId, "Test: updated by others");

        foreach (var client in new[] { mgr.Client, adm.Client })
        {
            var response = await client.PutAsJsonAsync($"/api/tasks/{task.Id}", UpdateBody("Updated"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task Another_member_cannot_read_update_change_status_assign_or_delete_403()
    {
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var task = await CreateTaskAsync(manager, CoreTeam, "Test: not yours", assignedToId: UserId);
        var otherMember = await factory.LoginAsync(SeedUsers.User2);

        await (await otherMember.GetAsync($"/api/tasks/{task.Id}")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await otherMember.PutAsJsonAsync($"/api/tasks/{task.Id}", UpdateBody("Hijacked"))).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await otherMember.PatchAsJsonAsync($"/api/tasks/{task.Id}/status", new { status = "Done" })).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await otherMember.PatchAsJsonAsync($"/api/tasks/{task.Id}/assignee", new { assignedToId = User2Id })).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await otherMember.DeleteAsync($"/api/tasks/{task.Id}")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Update_to_an_inactive_assignee_is_400_but_keeping_one_is_allowed()
    {
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var task = await CreateTaskAsync(manager, CoreTeam, "Test: inactive assignee");

        await (await manager.PutAsJsonAsync($"/api/tasks/{task.Id}", UpdateBody("Test: x") with { assignedToId = InactiveId }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation", "Assigned user is inactive");

        var legacyTaskId = await InsertTaskAsync(CoreTeam, "Test: legacy inactive assignee", ManagerId, InactiveId);
        var response = await manager.PutAsJsonAsync($"/api/tasks/{legacyTaskId}",
            UpdateBody("Test: legacy, edited") with { assignedToId = InactiveId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Assignee_can_change_status_but_not_edit_or_reassign()
    {
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var task = await CreateTaskAsync(manager, CoreTeam, "Test: assignee status", assignedToId: User2Id);
        var assignee = await factory.LoginAsync(SeedUsers.User2);

        var updated = await ReadTaskAsync(await assignee.PatchAsJsonAsync($"/api/tasks/{task.Id}/status", new { status = "done" }));
        Assert.Equal("Done", updated.Status);

        await (await assignee.PutAsJsonAsync($"/api/tasks/{task.Id}", UpdateBody("edit")))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await assignee.PatchAsJsonAsync($"/api/tasks/{task.Id}/assignee", new { assignedToId = UserId }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Only_creator_or_team_admin_can_delete()
    {
        var creator = await factory.RegisterAsync("Deleter");
        var otherManager = await factory.RegisterAsync("OtherMgr");
        var teamAdmin = await factory.RegisterAsync("TeamAdm");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(teamAdmin.Client, "Delete Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(teamAdmin.Client, teamId, creator.Email, "Manager");
        await TaskFlowApiFactory.AddTeamMemberAsync(teamAdmin.Client, teamId, otherManager.Email, "Manager");

        var mine = await CreateTaskAsync(creator.Client, teamId, "Test: delete own");
        var forAdmin = await CreateTaskAsync(creator.Client, teamId, "Test: deleted by admin");

        await (await otherManager.Client.DeleteAsync($"/api/tasks/{mine.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        Assert.Equal(HttpStatusCode.OK, (await creator.Client.DeleteAsync($"/api/tasks/{mine.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await teamAdmin.Client.DeleteAsync($"/api/tasks/{forAdmin.Id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_removes_comments_and_keeps_notifications_without_the_link()
    {
        var manager = await factory.LoginAsync(SeedUsers.Manager);
        var task = await CreateTaskAsync(manager, CoreTeam, "Test: delete with children", assignedToId: UserId);

        Guid commentId, notificationId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var comment = new Comment { TaskId = task.Id, UserId = UserId, Content = "Test comment" };
            var notification = new Notification
            {
                UserId = UserId, RelatedTaskId = task.Id, RelatedTeamId = CoreTeam,
                Type = NotificationType.TaskAssigned, Message = "Test notification"
            };
            db.AddRange(comment, notification);
            await db.SaveChangesAsync();
            (commentId, notificationId) = (comment.Id, notification.Id);
        }

        Assert.Equal(HttpStatusCode.OK, (await manager.DeleteAsync($"/api/tasks/{task.Id}")).StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            Assert.False(await db.Set<Comment>().AnyAsync(c => c.Id == commentId));
            var notification = await db.Set<Notification>().AsNoTracking().SingleAsync(n => n.Id == notificationId);
            Assert.Null(notification.RelatedTaskId);
        }
    }

    private sealed record TaskBody(Guid Id, Guid TeamId, string Title, string Description, string Status,
        string Priority, DateTime? DueDate, Guid CreatedById, Guid? AssignedToId, DateTime? UpdatedAt);

    private sealed record UpdateRequest(string title, string description, string priority, string status,
        DateTime? dueDate, Guid? assignedToId);

    private static UpdateRequest UpdateBody(string title) => new(title, "", "Medium", "Todo", null, null);

    private static async Task<TaskBody> CreateTaskAsync(HttpClient client, Guid teamId, string title, Guid? assignedToId = null)
    {
        var response = await client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title, description = "", priority = "Medium", assignedToId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadTaskAsync(response);
    }

    private static async Task<TaskBody> ReadTaskAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<TaskBody>>())!.Data!;
    }

    private async Task<Guid> InsertTaskAsync(Guid teamId, string title, Guid createdBy, Guid? assignedTo)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var task = new TaskItem { TeamId = teamId, Title = title, CreatedByUserId = createdBy, AssignedToUserId = assignedTo };
        db.Add(task);
        await db.SaveChangesAsync();
        return task.Id;
    }
}
