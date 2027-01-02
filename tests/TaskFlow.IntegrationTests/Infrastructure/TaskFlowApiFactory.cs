using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.Infrastructure.Services.Email;
using Testcontainers.PostgreSql;

namespace TaskFlow.IntegrationTests.Infrastructure;

/// <summary>
/// Runs the real API in memory against a throw-away PostgreSQL 17 container (never the development database).
/// The environment is Development, so Program.cs applies the migrations and inserts the seed data on start.
/// One instance is shared by every test class in the <see cref="ApiCollection"/>.
/// </summary>
public sealed class TaskFlowApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestJwtSecret = "integration-tests-only-signing-key-0123456789abcdef";

    private readonly string _mediaRootDir = Path.Combine(Path.GetTempPath(), $"taskflow-tests-media-{Guid.NewGuid():N}");

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:17")
        .WithDatabase("taskflow_tests")
        .WithUsername("taskflow")
        .WithPassword("taskflow-tests")
        .Build();

    public string ConnectionString => _database.GetConnectionString();

    public FakeEmailService Emails { get; } = new();
    public FakeGoogleTokenValidator GoogleTokens { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        var settings = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = ConnectionString,
            ["JwtSettings:Secret"] = TestJwtSecret,
            ["GoogleAuth:ClientId"] = "test-google-client-id.apps.googleusercontent.com",
            ["Seed:ResetDatabase"] = "false",
            ["Reminders:Enabled"] = "false",
            ["Smtp:Enabled"] = "true",
            ["Outbox:Enabled"] = "false",
            ["Media:RootDir"] = _mediaRootDir,
            ["Auth:TokenCheckCacheSeconds"] = "0",
            ["RateLimiting:Auth:PermitLimit"] = "100000"
        };
        foreach (var (key, value) in settings)
            builder.UseSetting(key, value);

        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(settings));

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Emails);
            services.RemoveAll<IGoogleTokenValidator>();
            services.AddSingleton<IGoogleTokenValidator>(GoogleTokens);
        });
    }

    public async Task InitializeAsync() => await _database.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        try
        {
            if (Directory.Exists(_mediaRootDir))
                Directory.Delete(_mediaRootDir, recursive: true);
        }
        catch
        {
            // Best-effort cleanup of test temp dir.
        }
    }

    public HttpClient CreateAnonymousClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public async Task<HttpClient> LoginAsync(string email, string password = DataSeeder.DefaultPassword)
    {
        var client = CreateAnonymousClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();

        var body = await response.Content.ReadFromJsonAsync<ApiResult<LoginData>>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Data!.Token);
        return client;
    }

    /// <summary>Registers a fresh account and logs it in (no global role).</summary>
    public async Task<TestUser> RegisterAsync(string firstName, string lastName = "Tester")
    {
        const string password = TestUser.Password;
        var email = $"test.{Guid.NewGuid():N}@taskflow.test";
        var anonymous = CreateAnonymousClient();
        var registered = await anonymous.PostAsJsonAsync("/api/auth/register", new { firstName, lastName, email, password });
        registered.EnsureSuccessStatusCode();

        var login = await anonymous.PostAsJsonAsync("/api/auth/login", new { email, password });
        login.EnsureSuccessStatusCode();
        var data = (await login.Content.ReadFromJsonAsync<ApiResult<LoginData>>())!.Data!;

        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", data.Token);
        return new TestUser(data.User.Id, $"{firstName} {lastName}", data.Token, client, email);
    }

    /// <summary>Creates a team owned by <paramref name="client"/> (caller becomes Admin) and returns its id.</summary>
    public static async Task<Guid> CreateTeamAsync(HttpClient client, string name, string description = "")
    {
        var response = await client.PostAsJsonAsync("/api/teams", new { name, description });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ApiResult<TeamIdData>>())!.Data!.Id;
    }

    /// <summary>Adds a registered user to a team by email (must be called by a team Admin).</summary>
    public static async Task AddTeamMemberAsync(HttpClient adminClient, Guid teamId, string email, string role = "Member")
    {
        var response = await adminClient.PostAsJsonAsync($"/api/teams/{teamId}/members", new { email, role });
        response.EnsureSuccessStatusCode();
    }

    private sealed record TeamIdData(Guid Id);
}

public sealed record TestUser(Guid Id, string FullName, string Token, HttpClient Client, string Email)
{
    public const string Password = "Test-P@ssw0rd";
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<TaskFlowApiFactory>
{
    public const string Name = "TaskFlow API";
}

public sealed record ApiResult<T>(bool IsSuccess, T? Data);

public sealed record LoginData(string Token, UserData User, DateTime ExpiresAt);

public sealed record UserData(Guid Id, string FirstName, string LastName, string Email, bool HasPassword = true);

public static class SeedUsers
{
    public const string Admin = "admin@taskflow.dev";
    public const string Manager = "manager@taskflow.dev";
    public const string User = "user@taskflow.dev";
    public const string User2 = "user2@taskflow.dev";
    public const string Inactive = "inactive@taskflow.dev";
}

public static class SeedTeams
{
    public static readonly Guid CorePlatform = DataSeeder.TeamIds.CorePlatform;
    public static readonly Guid MobileApp = DataSeeder.TeamIds.MobileApp;
}
