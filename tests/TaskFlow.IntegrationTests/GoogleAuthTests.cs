using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

[Collection(ApiCollection.Name)]
public sealed class GoogleAuthTests(TaskFlowApiFactory factory)
{
    [Fact]
    public async Task Providers_endpoint_exposes_google_client_id_without_secrets()
    {
        var client = factory.CreateAnonymousClient();

        var response = await client.GetAsync("/api/auth/providers");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<ApiResult<ProvidersData>>();
        Assert.True(body!.IsSuccess);
        Assert.True(body.Data!.Google.Enabled);
        Assert.Equal("test-google-client-id.apps.googleusercontent.com", body.Data.Google.ClientId);
    }

    [Fact]
    public async Task New_google_user_creates_passwordless_account_and_receives_jwt()
    {
        var email = $"google.{Guid.NewGuid():N}@gmail.com";
        var token = $"valid-google-{Guid.NewGuid():N}";
        factory.GoogleTokens.Register(token, new GoogleUserInfo(
            Subject: $"sub-{Guid.NewGuid():N}",
            Email: email.ToUpperInvariant(),
            EmailVerified: true,
            FirstName: "Gina",
            LastName: "Google"));

        var anonymous = factory.CreateAnonymousClient();
        var response = await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = token });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var login = (await response.Content.ReadFromJsonAsync<ApiResult<LoginData>>())!.Data!;
        Assert.False(string.IsNullOrEmpty(login.Token));
        Assert.Equal(email, login.User.Email);
        Assert.False(login.User.HasPassword);

        // Authenticated calls work with the issued TaskFlow JWT.
        var authed = factory.CreateAnonymousClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        Assert.Equal(HttpStatusCode.OK, (await authed.GetAsync("/api/users/me")).StatusCode);

        // First-time Google user receives exactly one Welcome notification.
        var firstNotes = (await authed.GetFromJsonAsync<ApiResult<Page<NotificationBody>>>("/api/notifications"))!.Data!.Items;
        var welcome = Assert.Single(firstNotes);
        Assert.Equal("Welcome", welcome.Type);
        Assert.False(welcome.IsRead);

        // Second Google login does not duplicate the Welcome notification.
        var secondLoginResp = await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = token });
        Assert.Equal(HttpStatusCode.OK, secondLoginResp.StatusCode);
        var secondNotes = (await authed.GetFromJsonAsync<ApiResult<Page<NotificationBody>>>("/api/notifications"))!.Data!.Items;
        Assert.Single(secondNotes, n => n.Type == "Welcome");

        // Password login and change-password are rejected for passwordless accounts.
        await (await anonymous.PostAsJsonAsync("/api/auth/login", new { email, password = "any-password" }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Unauthorized", "Invalid email or password");

        await (await authed.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "any", newPassword = "New-Password-123" }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest, "Validation", "Password login is not enabled for this account.");
    }

    [Fact]
    public async Task Existing_password_user_links_google_id_without_duplication()
    {
        var existing = await factory.RegisterAsync("Link", "Me");
        var subject = $"sub-link-{Guid.NewGuid():N}";
        var token = $"valid-link-{Guid.NewGuid():N}";
        factory.GoogleTokens.Register(token, new GoogleUserInfo(
            Subject: subject,
            Email: existing.Email,
            EmailVerified: true,
            FirstName: "Link",
            LastName: "Me"));

        var response = await factory.CreateAnonymousClient()
            .PostAsJsonAsync("/api/auth/google", new { idToken = token });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var login = (await response.Content.ReadFromJsonAsync<ApiResult<LoginData>>())!.Data!;
        Assert.Equal(existing.Id, login.User.Id);
        Assert.True(login.User.HasPassword);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var matches = await db.Users.Where(u => u.Email == existing.Email).ToListAsync();
        var user = Assert.Single(matches);
        Assert.Equal(subject, user.GoogleId);
    }

    [Fact]
    public async Task Invalid_unverified_empty_and_inactive_google_logins_are_rejected()
    {
        var anonymous = factory.CreateAnonymousClient();

        // Empty token -> 400
        await (await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = "" }))
            .ShouldBeProblemAsync(HttpStatusCode.BadRequest);

        // Unknown / invalid token -> 401
        await (await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = "unknown-token" }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Unauthorized", "Invalid Google token");

        // Unverified email -> 401
        var unverifiedToken = $"unverified-{Guid.NewGuid():N}";
        factory.GoogleTokens.Register(unverifiedToken, new GoogleUserInfo(
            Subject: $"sub-unv-{Guid.NewGuid():N}",
            Email: $"unv.{Guid.NewGuid():N}@gmail.com",
            EmailVerified: false,
            FirstName: "No",
            LastName: "Verify"));
        await (await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = unverifiedToken }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Unauthorized", "Google account email is not verified");

        // Inactive user -> 401
        var inactiveToken = $"inactive-{Guid.NewGuid():N}";
        factory.GoogleTokens.Register(inactiveToken, new GoogleUserInfo(
            Subject: $"sub-ina-{Guid.NewGuid():N}",
            Email: SeedUsers.Inactive,
            EmailVerified: true,
            FirstName: "Inactive",
            LastName: "User"));
        await (await anonymous.PostAsJsonAsync("/api/auth/google", new { idToken = inactiveToken }))
            .ShouldBeProblemAsync(HttpStatusCode.Unauthorized, "Unauthorized", "Invalid email or password");
    }

    private sealed record ProvidersData(GoogleProviderData Google);
    private sealed record GoogleProviderData(bool Enabled, string? ClientId);
    private sealed record NotificationBody(Guid Id, string Type, string Message, bool IsRead);
    private sealed record Page<T>(List<T> Items);
}
