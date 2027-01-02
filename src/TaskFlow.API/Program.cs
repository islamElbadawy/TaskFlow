using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.Tokens;
using TaskFlow.Application;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Infrastructure;
using Microsoft.EntityFrameworkCore;
using TaskFlow.API.Common;
using TaskFlow.API.Hubs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Infrastructure;

var builder = WebApplication.CreateBuilder(args);


// Add services to the container
builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
{
    // Requests MVC can't bind (malformed JSON, wrong types, missing required fields) get the same shape as validator
    // failures: 400 ValidationProblemDetails with title "Validation" and an errors object per field.
    options.InvalidModelStateResponseFactory = context =>
    {
        var problem = context.HttpContext.RequestServices.GetRequiredService<ProblemDetailsFactory>()
            .CreateValidationProblemDetails(context.HttpContext, context.ModelState, StatusCodes.Status400BadRequest,
                title: "Validation", detail: "One or more validation errors occurred.");
        return new BadRequestObjectResult(problem) { ContentTypes = { "application/problem+json" } };
    };
});
builder.Services.AddEndpointsApiExplorer();

// Errors: expected failures become ProblemDetails in the controllers (ResultExtensions), unexpected exceptions
// are logged and returned as a 500 ProblemDetails, and empty 4xx responses (401/403/404) get a ProblemDetails body.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddSwaggerGen();

// Configure JWT Settings
var jwtSettings = builder.Configuration.GetSection("JwtSettings");
builder.Services.Configure<JwtSettings>(jwtSettings);

// Add JWT Authentication
// The signing secret is NOT stored in appsettings.json. Provide it via user-secrets in development
// (dotnet user-secrets set "JwtSettings:Secret" "<random 32+ byte value>") or the
// JwtSettings__Secret environment variable / a vault in other environments.
var key = Encoding.UTF8.GetBytes(jwtSettings.Get<JwtSettings>()?.Secret ?? "");
if (key.Length < 32)
    throw new InvalidOperationException(
        "JwtSettings:Secret is missing or shorter than 32 bytes. Set it with user-secrets or an environment variable.");
builder.Services.AddAuthentication(x =>
    {
        x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = jwtSettings.Get<JwtSettings>()?.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtSettings.Get<JwtSettings>()?.Audience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
        };

        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
            // Deactivated or deleted users are rejected even with an unexpired token (one PK lookup per request).
            OnTokenValidated = ActiveUserTokenCheck.ValidateAsync
        };
    });

builder.Services.AddAuthorization();


builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Trust the reverse proxy (e.g. Nginx in Docker Compose on a bridge network) instead of loopback only.
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// CORS: browsers may call the API, and the SignalR hub (which sends credentials), only from the origins listed in
// Cors:AllowedOrigins. appsettings.json lists none (no cross-origin access); Development allows local front-end ports.
const string FrontendCorsPolicy = "Frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy =>
{
    if (allowedOrigins.Length > 0)
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("Retry-After");
}));

// Login and register: a fixed window per client IP (RateLimiting:Auth), 429 when exceeded.
builder.Services.AddTaskFlowRateLimiting(builder.Configuration);

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
});

builder.Services.AddApplication();

// Add Infrastructure Layer (Database, Repositories)
builder.Services.AddInfrastructure(builder.Configuration);

// Add SignalR
builder.Services.AddSignalR();
// Register real-time notifier and active hub connection tracker (used by NotificationHub + NotificationService)
builder.Services.AddSingleton<TaskFlow.Application.Common.Interfaces.IRealTimeNotifier, TaskFlow.API.Services.RealTimeNotifier>();
builder.Services.AddSingleton<TaskFlow.Application.Common.Interfaces.IUserConnectionTracker, TaskFlow.API.Services.UserConnectionTracker>();

var app = builder.Build();

// Configure the HTTP request pipeline
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseResponseCompression();
app.UseForwardedHeaders();
if (!app.Configuration.GetValue<bool>("DisableHttpsRedirection"))
{
    app.UseHttpsRedirection();
}
app.UseCors(FrontendCorsPolicy);
app.UseRateLimiter();
app.UseAuthorization();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications");

// Database setup. Development always applies migrations and inserts missing seed data on startup.
// Non-Development environments only run MigrateAsync() when AUTO_MIGRATE=true (default false) and are never seeded.
// Opt-in reset, Development only: drops the database, re-applies migrations and reseeds, e.g.
//   dotnet run -- --Seed:ResetDatabase=true
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TaskFlow.Infrastructure.Data.Context.ApplicationDbContext>();

    if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Seed:ResetDatabase"))
        await db.Database.EnsureDeletedAsync();

    var shouldAutoMigrate = app.Environment.IsDevelopment()
        || string.Equals(app.Configuration["AUTO_MIGRATE"]?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    if (shouldAutoMigrate)
    {
        await db.Database.MigrateAsync();
    }

    if (app.Environment.IsDevelopment())
    {
        var seeder = scope.ServiceProvider.GetRequiredService<TaskFlow.Infrastructure.Data.Seeding.DataSeeder>();
        await seeder.SeedAsync();
    }

    // Optional: promote an existing account to Super Admin on startup in any environment.
    var superAdminEmail = app.Configuration["SUPER_ADMIN_EMAIL"]?.Trim().ToLowerInvariant();
    if (!string.IsNullOrEmpty(superAdminEmail))
    {
        await db.Users
            .Where(u => u.Email == superAdminEmail && !u.IsSuperAdmin)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsSuperAdmin, true));
    }
}

app.Run();
// Makes the implicit Program class visible to WebApplicationFactory<Program> in the integration tests.
public partial class Program { }
