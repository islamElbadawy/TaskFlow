using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class TaskHistoryTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Task_history_tracks_creation_status_transitions_assignments_edits_and_attachments()
    {
        var owner = await factory.RegisterAsync("HistOwner");
        var assignee = await factory.RegisterAsync("HistAssignee");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "History Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, assignee.Email, "Member");

        // Create task -> TaskCreated
        var createResp = await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks", new
        {
            title = "Track my history",
            description = "Initial description",
            priority = "Low"
        });
        Assert.Equal(HttpStatusCode.OK, createResp.StatusCode);
        var taskId = (await createResp.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;

        // Change status Todo -> InProgress -> StatusChanged
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/status", new { status = "InProgress" })).StatusCode);

        // Create a second task in InProgress and reorder within the same column -> NO extra StatusChanged
        var secondTaskResp = await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks", new
        {
            title = "Anchor task",
            description = "",
            priority = "Low"
        });
        var secondTaskId = (await secondTaskResp.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PatchAsJsonAsync($"/api/tasks/{secondTaskId}/status", new { status = "InProgress" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/move",
                new { status = "InProgress", beforeTaskId = secondTaskId })).StatusCode);

        // Move across columns InProgress -> Done -> StatusChanged
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/move",
                new { status = "Done", beforeTaskId = (Guid?)null })).StatusCode);

        // Assign -> AssigneeChanged
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PatchAsJsonAsync($"/api/tasks/{taskId}/assignee",
                new { assignedToId = assignee.Id })).StatusCode);

        // Update title & priority -> PriorityChanged + TaskUpdated
        Assert.Equal(HttpStatusCode.OK,
            (await owner.Client.PutAsJsonAsync($"/api/tasks/{taskId}", new
            {
                title = "Track my history (updated)",
                description = "Updated description",
                priority = "High",
                status = "Done",
                dueDate = (DateTime?)null,
                assignedToId = assignee.Id
            })).StatusCode);

        // Upload PDF attachment by assignee -> AttachmentUploaded
        var pdfBytes = Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj\n<<>>\nendobj\ntrailer\n<<>>\n%%EOF");
        var uploadForm = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        uploadForm.Add(fileContent, "file", "spec.pdf");
        var upResp = await assignee.Client.PostAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments", uploadForm);
        Assert.Equal(HttpStatusCode.OK, upResp.StatusCode);
        var attachmentId = (await upResp.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;

        // Delete attachment -> AttachmentDeleted
        Assert.Equal(HttpStatusCode.OK,
            (await assignee.Client.DeleteAsync($"/api/teams/{teamId}/tasks/{taskId}/attachments/{attachmentId}")).StatusCode);

        // Read full history
        var historyResp = await owner.Client.GetFromJsonAsync<ApiResult<Page<TaskActivityBody>>>(
            $"/api/tasks/{taskId}/history?pageSize=50");
        var items = historyResp!.Data!.Items;

        Assert.Contains(items, a => a.Action == "TaskCreated" && a.ToValue == "Todo" && a.ActorUserId == owner.Id);

        var statusChanges = items.Where(a => a.Action == "StatusChanged").ToList();
        Assert.Equal(2, statusChanges.Count);
        Assert.Contains(statusChanges, a => a.FromValue == "Todo" && a.ToValue == "InProgress");
        Assert.Contains(statusChanges, a => a.FromValue == "InProgress" && a.ToValue == "Done");

        Assert.Contains(items, a => a.Action == "AssigneeChanged" && a.FromValue == null && a.ToValue == assignee.FullName);
        Assert.Contains(items, a => a.Action == "PriorityChanged" && a.FromValue == "Low" && a.ToValue == "High");
        Assert.Contains(items, a => a.Action == "TaskUpdated");

        var uploaded = Assert.Single(items, a => a.Action == "AttachmentUploaded");
        Assert.Equal(assignee.Id, uploaded.ActorUserId);
        Assert.Equal(assignee.FullName, uploaded.ActorName);
        Assert.Equal("spec.pdf", uploaded.ToValue);

        var deleted = Assert.Single(items, a => a.Action == "AttachmentDeleted");
        Assert.Equal(assignee.Id, deleted.ActorUserId);
        Assert.Equal("spec.pdf", deleted.FromValue);
    }

    [Fact]
    public async Task Task_history_enforces_team_membership_role_visibility_and_suspension()
    {
        var owner = await factory.RegisterAsync("VisOwner");
        var peer = await factory.RegisterAsync("VisPeer");
        var outsider = await factory.RegisterAsync("VisOutsider");
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);

        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "History Visibility Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, peer.Email, "Member");

        var createResp = await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks", new
        {
            title = "Private history task",
            description = "",
            priority = "Medium"
        });
        var taskId = (await createResp.Content.ReadFromJsonAsync<ApiResult<IdOnly>>())!.Data!.Id;

        // Owner sees history.
        Assert.Equal(HttpStatusCode.OK, (await owner.Client.GetAsync($"/api/tasks/{taskId}/history")).StatusCode);

        // Outsider, non-member Super Admin, and unrelated Member are all forbidden.
        await (await outsider.Client.GetAsync($"/api/tasks/{taskId}/history"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/tasks/{taskId}/history"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await peer.Client.GetAsync($"/api/tasks/{taskId}/history"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        // Suspended team locks out even the owner.
        Assert.Equal(HttpStatusCode.OK,
            (await superAdmin.PatchAsJsonAsync($"/api/admin/teams/{teamId}/suspend",
                new { isSuspended = true, reason = "Compliance review" })).StatusCode);
        await (await owner.Client.GetAsync($"/api/tasks/{taskId}/history"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    private sealed record IdOnly(Guid Id);
    private sealed record Page<T>(List<T> Items, int TotalCount);
    private sealed record TaskActivityBody(
        Guid Id,
        Guid TaskId,
        Guid? ActorUserId,
        string ActorName,
        string Action,
        string? FromValue,
        string? ToValue,
        DateTime CreatedAt);
}
