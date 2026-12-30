using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Infrastructure.Data.Seeding;
using TaskFlow.IntegrationTests.Infrastructure;

namespace TaskFlow.IntegrationTests;

/// <summary>Security checks: password changes revoke existing tokens (security stamp), tokens without stamp are
/// rejected, and change-password shares the auth rate limit.</summary>
[Collection(ApiCollection.Name)]
public sealed class TokenRevocationTests(TaskFlowApiFactory factory)
{
    private static readonly Guid AdminId = DataSeeder.UserIds.Admin;

    [Fact]
    public async Task Changing_the_password_revokes_every_existing_token()
    {
        var user = await factory.RegisterAsync("Petra");
        var otherSession = await factory.LoginAsync(user.Email, TestUser.Password);

        var changed = await user.Client.PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = TestUser.Password, newPassword = "Brand-N3w-P@ss" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await user.Client.GetAsync("/api/users/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await otherSession.GetAsync("/api/users/me")).StatusCode);

        var fresh = await factory.LoginAsync(user.Email, "Brand-N3w-P@ss");
        Assert.Equal(HttpStatusCode.OK, (await fresh.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task A_validly_signed_token_without_a_security_stamp_is_rejected()
    {
        var client = factory.CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TokenWithoutStamp(AdminId));

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/users/me")).StatusCode);
    }

    [Fact]
    public async Task Change_password_shares_the_auth_rate_limit()
    {
        await using var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimiting:Auth:PermitLimit", "3"));
        var client = limited.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var user = await factory.RegisterAsync("Guesser");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        var wrongGuess = new { currentPassword = "wrong-guess", newPassword = "Another-P@ss1" };

        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/auth/change-password", wrongGuess)).StatusCode);

        var rejected = await client.PostAsJsonAsync("/api/auth/change-password", wrongGuess);
        await rejected.ShouldBeProblemAsync(HttpStatusCode.TooManyRequests, "TooManyRequests", "Too many attempts. Try again later.");
    }

    private string TokenWithoutStamp(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var config = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["JwtSettings:Secret"]!));
        var token = new JwtSecurityTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString())]),
            Expires = DateTime.UtcNow.AddMinutes(5),
            Issuer = config["JwtSettings:Issuer"],
            Audience = config["JwtSettings:Audience"],
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256Signature)
        });
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
