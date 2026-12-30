using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed partial class PasswordResetTests(TaskFlowApiFactory factory)
{
    [GeneratedRegex(@"/reset-password\?token=([A-Za-z0-9_\-%]+)")]
    private static partial Regex TokenUrlRegex();

    [Fact]
    public async Task Full_forgot_and_reset_password_flow_revokes_old_sessions_and_prevents_reuse()
    {
        var user = await factory.RegisterAsync("Tariq");
        var anonymous = factory.CreateAnonymousClient();

        // Request reset email
        var forgot = await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);

        var email = Assert.Single(factory.Emails.SentTo(user.Email));
        Assert.Equal("Reset your Taskaty password", email.Subject);
        Assert.Contains("cid:taskaty-logo", email.HtmlBody);

        var token = ExtractToken(email.TextBody);

        // Reset password
        const string newPassword = "BrandNew!Password1";
        var reset = await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        // Old password fails
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = TestUser.Password })).StatusCode);

        // Pre-reset JWT is revoked
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.Client.GetAsync("/api/users/me")).StatusCode);

        // New password succeeds
        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = newPassword })).StatusCode);

        // Reusing the same token fails
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "AnotherPassword!2" })).StatusCode);
    }

    [Fact]
    public async Task Second_reset_request_invalidates_the_first_token()
    {
        var user = await factory.RegisterAsync("Hana");
        var anonymous = factory.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email })).StatusCode);

        var sent = factory.Emails.SentTo(user.Email);
        Assert.Equal(2, sent.Count);
        var firstToken = ExtractToken(sent[0].TextBody);
        var secondToken = ExtractToken(sent[1].TextBody);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token = firstToken, newPassword = "NewPassword!123" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token = secondToken, newPassword = "NewPassword!123" })).StatusCode);
    }

    [Fact]
    public async Task Unknown_and_inactive_accounts_return_ok_without_sending_email()
    {
        var anonymous = factory.CreateAnonymousClient();
        var missingEmail = $"nobody.{Guid.NewGuid():N}@taskflow.test";

        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = missingEmail })).StatusCode);
        Assert.Empty(factory.Emails.SentTo(missingEmail));

        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = SeedUsers.Inactive })).StatusCode);
        Assert.Empty(factory.Emails.SentTo(SeedUsers.Inactive));
    }

    [Fact]
    public async Task Expired_invalid_or_short_password_reset_is_rejected()
    {
        var user = await factory.RegisterAsync("Youssef");
        var anonymous = factory.CreateAnonymousClient();

        Assert.Equal(HttpStatusCode.OK,
            (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new { email = user.Email })).StatusCode);
        var token = ExtractToken(Assert.Single(factory.Emails.SentTo(user.Email)).TextBody);

        // Expire token in database
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.PasswordResetTokens
                .Where(t => t.UserId == user.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));
        }

        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = "ValidPassword!1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token = "not-a-real-token", newPassword = "ValidPassword!1" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new { token = "not-a-real-token", newPassword = "123" })).StatusCode);
    }

    private static string ExtractToken(string textBody)
    {
        var match = TokenUrlRegex().Match(textBody);
        Assert.True(match.Success, $"Could not find reset token URL in:\n{textBody}");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }
}
