using System.Net;
using System.Net.Http.Json;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class SuperAdminTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Regular_users_get_403_on_all_super_admin_endpoints()
    {
        var user = await factory.RegisterAsync("NonAdmin");

        await (await user.Client.GetAsync("/api/admin/teams"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.GetAsync($"/api/admin/teams/{SeedTeams.CorePlatform}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.PatchAsJsonAsync($"/api/admin/teams/{SeedTeams.CorePlatform}/suspend",
            new { isSuspended = true, reason = "Nope" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.GetAsync("/api/admin/users"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.PatchAsJsonAsync($"/api/admin/users/{user.Id}/status",
            new { isActive = false }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.DeleteAsync($"/api/admin/users/{user.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.GetAsync("/api/admin/audit-logs"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.GetAsync("/api/admin/announcements"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await user.Client.PostAsJsonAsync("/api/admin/announcements",
            new { title = "Hello", message = "World", targetAudience = "AllActiveUsers", sendEmail = false }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Super_admin_sees_team_creator_and_members_but_cannot_access_non_member_team_content()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);

        // Metadata list includes MobileApp (which admin@taskflow.dev is NOT a member of) plus its creator.
        var teams = await ReadAsync<List<AdminTeamBody>>(await superAdmin.GetAsync("/api/admin/teams"));
        var mobile = Assert.Single(teams, t => t.Id == SeedTeams.MobileApp);
        Assert.Equal("Mobile App", mobile.Name);
        Assert.True(mobile.MemberCount >= 1);
        Assert.True(mobile.TaskCount >= 1);
        Assert.NotNull(mobile.CreatedByUserId);
        Assert.False(string.IsNullOrWhiteSpace(mobile.CreatedByName));
        Assert.False(string.IsNullOrWhiteSpace(mobile.CreatedByEmail));

        // Team detail exposes creator metadata and member roster, never task titles/comments.
        var detail = await ReadAsync<AdminTeamDetailBody>(
            await superAdmin.GetAsync($"/api/admin/teams/{SeedTeams.MobileApp}"));
        Assert.Equal("Mobile App", detail.Name);
        Assert.Equal(mobile.CreatedByUserId, detail.CreatedByUserId);
        Assert.NotEmpty(detail.Members);
        Assert.Contains(detail.Members, m => m.Role == "Admin");

        // Zero-Content-Access: Super Admin is strictly forbidden from reading MobileApp's task content or comments.
        await (await superAdmin.GetAsync($"/api/teams/{SeedTeams.MobileApp}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/teams/{SeedTeams.MobileApp}/dashboard"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/teams/{SeedTeams.MobileApp}/members"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/teams/{SeedTeams.MobileApp}/tasks"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/tasks/{DataSeeder.TaskIds.DesignNotifications}"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await superAdmin.GetAsync($"/api/tasks/{DataSeeder.TaskIds.DesignNotifications}/comments"))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Suspending_a_team_causes_full_lockout_notifies_admin_and_reactivation_restores_access()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);
        var owner = await factory.RegisterAsync("LockOwner");
        var member = await factory.RegisterAsync("LockMember");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Lockout Test Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, member.Email, "Member");
        var task = await ReadAsync<IdOnly>(await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title = "Secret work", description = "", priority = "High", assignedToId = member.Id }));

        // Reason is required when suspending.
        await (await superAdmin.PatchAsJsonAsync($"/api/admin/teams/{teamId}/suspend",
            new { isSuspended = true, reason = "" }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        // Suspend team.
        var suspended = await ReadAsync<AdminTeamBody>(await superAdmin.PatchAsJsonAsync(
            $"/api/admin/teams/{teamId}/suspend",
            new { isSuspended = true, reason = "Policy violation review" }));
        Assert.True(suspended.IsSuspended);
        Assert.Equal("Policy violation review", suspended.SuspensionReason);

        // Full lockout: owner and member both get 403 containing the reason across reads and writes.
        var teamGet = await owner.Client.GetAsync($"/api/teams/{teamId}");
        await teamGet.ShouldBeProblemAsync(HttpStatusCode.Forbidden, "Forbidden",
            "This team has been suspended: Policy violation review");
        await (await owner.Client.GetAsync($"/api/teams/{teamId}/tasks")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await owner.Client.GetAsync($"/api/teams/{teamId}/members")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await owner.Client.GetAsync($"/api/tasks/{task.Id}")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await member.Client.GetAsync($"/api/tasks/{task.Id}/comments")).ShouldBeProblemAsync(HttpStatusCode.Forbidden);
        await (await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title = "Blocked", description = "", priority = "Low" }))
            .ShouldBeProblemAsync(HttpStatusCode.Forbidden);

        // Personal dashboard still displays the team as suspended and hides its tasks from recentTasks.
        var ownerDash = await ReadAsync<DashboardBody>(await owner.Client.GetAsync("/api/dashboard"));
        var summary = Assert.Single(ownerDash.Teams, t => t.Id == teamId);
        Assert.True(summary.IsSuspended);
        Assert.Equal("Policy violation review", summary.SuspensionReason);
        Assert.DoesNotContain(ownerDash.RecentTasks, t => t.TeamId == teamId);

        // Owner received TeamSuspended notification.
        var ownerNotes = await ReadAsync<Page<NotificationBody>>(await owner.Client.GetAsync("/api/notifications"));
        Assert.Contains(ownerNotes.Items, n => n.Type == "TeamSuspended" && n.RelatedTeamId == teamId);

        // Reactivate restores full access and notifies owner.
        var reactivated = await ReadAsync<AdminTeamBody>(await superAdmin.PatchAsJsonAsync(
            $"/api/admin/teams/{teamId}/suspend",
            new { isSuspended = false }));
        Assert.False(reactivated.IsSuspended);
        Assert.Equal(HttpStatusCode.OK, (await owner.Client.GetAsync($"/api/teams/{teamId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await member.Client.GetAsync($"/api/tasks/{task.Id}")).StatusCode);

        ownerNotes = await ReadAsync<Page<NotificationBody>>(await owner.Client.GetAsync("/api/notifications"));
        Assert.Contains(ownerNotes.Items, n => n.Type == "TeamReactivated" && n.RelatedTeamId == teamId);
    }

    [Fact]
    public async Task Super_admin_can_broadcast_announcements_to_all_active_or_team_admins_and_send_email()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);
        var teamAdmin = await factory.RegisterAsync("AnnAdmin");
        var regularMember = await factory.RegisterAsync("AnnMember");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(teamAdmin.Client, "Ann Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(teamAdmin.Client, teamId, regularMember.Email, "Member");

        // TeamAdminsOnly broadcast
        var adminsAnn = await ReadAsync<AnnouncementBody>(await superAdmin.PostAsJsonAsync("/api/admin/announcements",
            new
            {
                title = "Admin Notice",
                message = "New billing policy coming soon.",
                targetAudience = "TeamAdminsOnly",
                sendEmail = false
            }));
        Assert.True(adminsAnn.RecipientCount >= 1);

        var adminNotes = await ReadAsync<Page<NotificationBody>>(await teamAdmin.Client.GetAsync("/api/notifications"));
        Assert.Contains(adminNotes.Items, n => n.Type == "SystemAnnouncement" && n.Message.Contains("Admin Notice"));

        var memberNotes = await ReadAsync<Page<NotificationBody>>(await regularMember.Client.GetAsync("/api/notifications"));
        Assert.DoesNotContain(memberNotes.Items, n => n.Type == "SystemAnnouncement" && n.Message.Contains("Admin Notice"));

        // AllActiveUsers broadcast with email
        var allAnn = await ReadAsync<AnnouncementBody>(await superAdmin.PostAsJsonAsync("/api/admin/announcements",
            new
            {
                title = "v2.0 Released",
                message = "Multi-team boards and Google Sign-In are now live!",
                targetAudience = "AllActiveUsers",
                sendEmail = true
            }));
        Assert.True(allAnn.RecipientCount >= 2);
        Assert.True(allAnn.SendEmail);

        memberNotes = await ReadAsync<Page<NotificationBody>>(await regularMember.Client.GetAsync("/api/notifications"));
        Assert.Contains(memberNotes.Items, n => n.Type == "SystemAnnouncement" && n.Message.Contains("v2.0 Released"));
        Assert.Contains(factory.Emails.SentTo(regularMember.Email), m => m.TextBody.Contains("v2.0 Released"));

        // History endpoint returns both announcements.
        var history = await ReadAsync<List<AnnouncementBody>>(await superAdmin.GetAsync("/api/admin/announcements"));
        Assert.Contains(history, a => a.Id == adminsAnn.Id);
        Assert.Contains(history, a => a.Id == allAnn.Id);
    }

    [Fact]
    public async Task Announcement_email_renders_full_untruncated_bulleted_body_and_title_subject()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);
        var recipient = await factory.RegisterAsync("ReleaseNoteUser");

        var title = "Taskaty Major Release";
        var tailMarker = "TAIL_MARKER_PAST_500_CHARS";
        var message =
            "We shipped a major update with multiple improvements:\n" +
            "- Multi-team workspaces with independent per-team roles including Admin, Manager, and Member permissions.\n" +
            "- Faster sign-in with Google Sign-In directly from the login and registration screens.\n" +
            "- Profile photos and task attachments supporting PNG, JPG, WebP, and PDF with automatic server-side compression.\n" +
            "- Forgot and reset password workflow using single-use hashed links delivered over branded email.\n" +
            "- Branded Taskaty HTML emails with inline logo, live SignalR notifications, and an interactive Welcome Tour.\n" +
            $"Final note: {tailMarker}";
        Assert.True(message.Length > 500, $"Expected test message > 500 chars, got {message.Length}");

        var created = await ReadAsync<AnnouncementBody>(await superAdmin.PostAsJsonAsync("/api/admin/announcements",
            new
            {
                title,
                message,
                targetAudience = "AllActiveUsers",
                sendEmail = true
            }));
        Assert.True(created.SendEmail);

        // In-app notification stays within the 500-char column limit.
        var notes = await ReadAsync<Page<NotificationBody>>(await recipient.Client.GetAsync("/api/notifications"));
        var annNote = Assert.Single(notes.Items, n => n.Type == "SystemAnnouncement" && n.Message.Contains(title));
        Assert.True(annNote.Message.Length <= 500);

        // Email carries the full untruncated release notes with HTML list formatting and CTA.
        var email = Assert.Single(factory.Emails.SentTo(recipient.Email), m => m.Subject.Contains(title));
        Assert.Contains("Taskaty — " + title, email.Subject);
        Assert.Contains("<ul", email.HtmlBody);
        Assert.Contains("<li", email.HtmlBody);
        Assert.Contains(tailMarker, email.HtmlBody);
        Assert.Contains(tailMarker, email.TextBody);
        Assert.Contains("cid:taskaty-logo", email.HtmlBody);
        Assert.Contains("Open Taskaty", email.HtmlBody);
    }

    [Fact]
    public async Task Super_admin_can_list_deactivate_reactivate_and_delete_users_with_safety_guards()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);
        var cleanUser = await factory.RegisterAsync("CleanTarget");
        var owner = await factory.RegisterAsync("GuardOwner");
        var commenter = await factory.RegisterAsync("GuardCommenter");

        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Guard Team");
        await TaskFlowApiFactory.AddTeamMemberAsync(owner.Client, teamId, commenter.Email, "Member");
        var task = await ReadAsync<IdOnly>(await owner.Client.PostAsJsonAsync($"/api/teams/{teamId}/tasks",
            new { title = "Protected task", description = "", priority = "Low", assignedToId = commenter.Id }));
        Assert.Equal(HttpStatusCode.OK,
            (await commenter.Client.PostAsJsonAsync($"/api/tasks/{task.Id}/comments",
                new { content = "Protected comment" })).StatusCode);

        // Search users list.
        var found = await ReadAsync<Page<AdminUserBody>>(
            await superAdmin.GetAsync($"/api/admin/users?search={Uri.EscapeDataString(cleanUser.Email)}"));
        var listed = Assert.Single(found.Items);
        Assert.Equal(cleanUser.Id, listed.Id);
        Assert.True(listed.IsActive);

        // Cannot deactivate or delete self.
        await (await superAdmin.PatchAsJsonAsync($"/api/admin/users/{DataSeeder.UserIds.Admin}/status",
            new { isActive = false })).ShouldBeProblemAsync(HttpStatusCode.Conflict);
        await (await superAdmin.DeleteAsync($"/api/admin/users/{DataSeeder.UserIds.Admin}"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);

        // Deactivate immediately revokes existing JWT; reactivate allows login again.
        var deactivated = await ReadAsync<AdminUserBody>(await superAdmin.PatchAsJsonAsync(
            $"/api/admin/users/{cleanUser.Id}/status", new { isActive = false }));
        Assert.False(deactivated.IsActive);
        Assert.Equal(HttpStatusCode.Unauthorized, (await cleanUser.Client.GetAsync("/api/users/me")).StatusCode);

        var inactiveFilter = await ReadAsync<Page<AdminUserBody>>(
            await superAdmin.GetAsync($"/api/admin/users?isActive=false&search={Uri.EscapeDataString(cleanUser.Email)}"));
        Assert.Single(inactiveFilter.Items);

        var reactivated = await ReadAsync<AdminUserBody>(await superAdmin.PatchAsJsonAsync(
            $"/api/admin/users/{cleanUser.Id}/status", new { isActive = true }));
        Assert.True(reactivated.IsActive);
        var relogin = await factory.LoginAsync(cleanUser.Email, TestUser.Password);
        Assert.Equal(HttpStatusCode.OK, (await relogin.GetAsync("/api/users/me")).StatusCode);

        // Deleting last active admin, task creator, or commenter returns 409 Conflict.
        await (await superAdmin.DeleteAsync($"/api/admin/users/{owner.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);
        await (await superAdmin.DeleteAsync($"/api/admin/users/{commenter.Id}"))
            .ShouldBeProblemAsync(HttpStatusCode.Conflict);

        // Deleting a clean user succeeds and immediately rejects their token.
        Assert.Equal(HttpStatusCode.OK, (await superAdmin.DeleteAsync($"/api/admin/users/{cleanUser.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await relogin.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task Super_admin_audit_logs_track_admin_and_system_actions_with_filtering()
    {
        var superAdmin = await factory.LoginAsync(SeedUsers.Admin);
        var tempUser = await factory.RegisterAsync("AuditTemp");
        var owner = await factory.RegisterAsync("AuditOwner");
        var teamId = await TaskFlowApiFactory.CreateTeamAsync(owner.Client, "Audit Tracked Team");

        Assert.Equal(HttpStatusCode.OK, (await superAdmin.PatchAsJsonAsync(
            $"/api/admin/teams/{teamId}/suspend",
            new { isSuspended = true, reason = "Audit check" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await superAdmin.PatchAsJsonAsync(
            $"/api/admin/users/{tempUser.Id}/status",
            new { isActive = false })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await superAdmin.DeleteAsync($"/api/admin/users/{tempUser.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await superAdmin.PostAsJsonAsync("/api/admin/announcements",
            new
            {
                title = "Audit Announcement",
                message = "Logged in audit trail",
                targetAudience = "TeamAdminsOnly",
                sendEmail = false
            })).StatusCode);

        var teamLogs = await ReadAsync<Page<AuditLogBody>>(
            await superAdmin.GetAsync($"/api/admin/audit-logs?targetType=Team&search={Uri.EscapeDataString("Audit Tracked Team")}"));
        Assert.Contains(teamLogs.Items, l => l.Action == "TeamCreated" && l.TargetId == teamId);
        Assert.Contains(teamLogs.Items, l => l.Action == "TeamSuspended" && l.TargetId == teamId && l.Details == "Audit check");

        var deletedLogs = await ReadAsync<Page<AuditLogBody>>(
            await superAdmin.GetAsync($"/api/admin/audit-logs?action=UserDeleted&search={Uri.EscapeDataString(tempUser.Email)}"));
        var deletedEntry = Assert.Single(deletedLogs.Items);
        Assert.Equal("User", deletedEntry.TargetType);
        Assert.Equal(tempUser.Id, deletedEntry.TargetId);
        Assert.Contains(tempUser.Email, deletedEntry.TargetLabel);

        var annLogs = await ReadAsync<Page<AuditLogBody>>(
            await superAdmin.GetAsync($"/api/admin/audit-logs?action=AnnouncementBroadcast&search={Uri.EscapeDataString("Audit Announcement")}"));
        Assert.Single(annLogs.Items);
    }

    private sealed record IdOnly(Guid Id);
    private sealed record AdminTeamBody(Guid Id, string Name, bool IsSuspended, string? SuspensionReason,
        int MemberCount, int TaskCount, Guid? CreatedByUserId, string? CreatedByName, string? CreatedByEmail);
    private sealed record AdminTeamMemberBody(Guid UserId, string FullName, string Email, string Role, bool IsActive);
    private sealed record AdminTeamDetailBody(Guid Id, string Name, Guid? CreatedByUserId,
        string? CreatedByName, string? CreatedByEmail, List<AdminTeamMemberBody> Members);
    private sealed record AdminUserBody(Guid Id, string FullName, string Email, bool IsActive, bool IsSuperAdmin);
    private sealed record AuditLogBody(Guid Id, Guid? ActorUserId, string ActorName, string ActorEmail,
        string Action, string TargetType, Guid? TargetId, string? TargetLabel, string? Details);
    private sealed record TeamSummaryBody(Guid Id, bool IsSuspended, string? SuspensionReason);
    private sealed record RecentTaskBody(Guid Id, Guid TeamId);
    private sealed record DashboardBody(List<TeamSummaryBody> Teams, List<RecentTaskBody> RecentTasks);
    private sealed record NotificationBody(Guid Id, string Type, string Message, Guid? RelatedTeamId);
    private sealed record Page<T>(List<T> Items);
    private sealed record AnnouncementBody(Guid Id, string Title, string Message, string TargetAudience,
        bool SendEmail, int RecipientCount);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResult<T>>())!.Data!;
    }
}
