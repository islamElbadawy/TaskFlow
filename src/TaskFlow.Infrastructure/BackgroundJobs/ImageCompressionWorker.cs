using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Settings;

namespace TaskFlow.Infrastructure.BackgroundJobs;

/// <summary>
/// Drains queued image compression jobs through <see cref="IMediaProcessor"/> (ported from Uhda's ImageProcessingWorker).
/// </summary>
public sealed class ImageCompressionWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IMediaProcessingSignal _signal;
    private readonly IOptions<MediaSettings> _settings;
    private readonly ILogger<ImageCompressionWorker> _logger;

    public ImageCompressionWorker(
        IServiceScopeFactory scopeFactory,
        IMediaProcessingSignal signal,
        IOptions<MediaSettings> settings,
        ILogger<ImageCompressionWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _signal = signal;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.Value.WorkerEnabled)
            return;

        await RunRecoveryOnceAsync(stoppingToken, "startup backlog drain");

        await Task.WhenAll(
            DrainSignalAsync(stoppingToken),
            RunPeriodicRecoveryAsync(stoppingToken));
    }

    private async Task DrainSignalAsync(CancellationToken stoppingToken)
    {
        await foreach (var assetId in _signal.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IMediaProcessor>();
                await processor.ProcessAssetAsync(assetId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled failure while compressing media asset {AssetId}.", assetId);
            }
        }
    }

    private async Task RunPeriodicRecoveryAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, _settings.Value.RecoveryIntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await RunRecoveryOnceAsync(stoppingToken, "periodic recovery sweep");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }

    private async Task RunRecoveryOnceAsync(CancellationToken stoppingToken, string phase)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<IMediaProcessor>();
            await processor.RecoverAndDrainPendingAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Image compression {Phase} encountered an error.", phase);
        }
    }
}
