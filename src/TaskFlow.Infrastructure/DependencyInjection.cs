using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Settings;
using TaskFlow.Domain.Interfaces;
using TaskFlow.Infrastructure.BackgroundJobs;
using TaskFlow.Infrastructure.Data.Context;
using TaskFlow.Infrastructure.Data.Repositories;
using TaskFlow.Infrastructure.Services;
using TaskFlow.Infrastructure.Services.Email;

namespace TaskFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration
    )
    {
        // Database (PostgreSQL). The connection string's password comes from user-secrets / environment.
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");
        services.AddDbContextPool<ApplicationDbContext>(
            options => ApplicationDbContext.Configure(options, connectionString),
            poolSize: 128);


        // Repository pattern & SQL-aggregated read store
        services.AddScoped(typeof(IRepository<>), typeof(Repository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IDashboardReadStore, Data.Queries.DashboardReadStore>();
        services.AddScoped<IJwtService, JwtService>();

        // In-memory auth check cache (short TTL + immediate invalidation on revocation/deactivation)
        services.AddMemoryCache();
        services.AddOptions<AuthCacheSettings>()
            .BindConfiguration(AuthCacheSettings.SectionName);
        services.AddSingleton<IUserAuthCache, MemoryUserAuthCache>();

        // Services
        services.AddScoped<IPasswordService, PasswordService>();
        services.AddOptions<AppSettings>()
            .BindConfiguration(AppSettings.SectionName)
            .PostConfigure(options =>
            {
                var envUrl = configuration["APP_PUBLIC_URL"];
                if (!string.IsNullOrWhiteSpace(envUrl))
                    options.PublicUrl = envUrl.Trim();
            });
        services.AddOptions<GoogleAuthSettings>()
            .BindConfiguration(GoogleAuthSettings.SectionName)
            .PostConfigure(options =>
            {
                if (string.IsNullOrWhiteSpace(options.ClientId))
                    options.ClientId = configuration["GOOGLE_CLIENT_ID"] ?? string.Empty;
            });
        services.AddScoped<IGoogleTokenValidator, GoogleTokenValidator>();
        services.AddScoped<Data.Seeding.DataSeeder>();
        services.AddScoped<TaskFlow.Application.Common.Interfaces.INotificationService, NotificationService>();
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUserService, CurrentUserService>();

        // Email: delivered asynchronously via the transactional outbox over MailKit SMTP (off unless Smtp:Enabled is true).
        services.AddOptions<SmtpSettings>()
            .BindConfiguration(SmtpSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<IEmailSender, SmtpEmailSender>();

        // Deadline reminders: a background job every Reminders:IntervalMinutes (on unless Reminders:Enabled is false).
        services.AddOptions<ReminderSettings>()
            .BindConfiguration(ReminderSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddHostedService<DeadlineReminderWorker>();

        // Transactional outbox: sends staged emails asynchronously, retries with backoff, and purges old Sent rows.
        services.AddOptions<OutboxSettings>()
            .BindConfiguration(OutboxSettings.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<OutboxSignal>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
        services.AddHostedService<OutboxProcessorWorker>();

        // Media storage (local disk today, swap-ready for object storage) & async SkiaSharp WebP compression worker.
        services.AddOptions<MediaSettings>()
            .BindConfiguration(MediaSettings.SectionName)
            .PostConfigure(options =>
            {
                if (string.IsNullOrWhiteSpace(options.RootDir))
                    options.RootDir = configuration["MEDIA_ROOT_DIR"];
            });
        services.AddSingleton<IMediaStorage, TaskFlow.Infrastructure.Services.Media.LocalFileMediaStorage>();
        services.AddSingleton<IImageProcessor, TaskFlow.Infrastructure.Services.Media.SkiaSharpImageProcessor>();
        services.AddSingleton<IMediaProcessingSignal, TaskFlow.Infrastructure.Services.Media.ChannelMediaProcessingSignal>();
        services.AddScoped<IMediaProcessor, TaskFlow.Infrastructure.Services.Media.MediaProcessor>();
        services.AddHostedService<ImageCompressionWorker>();


        return services;
    }
}