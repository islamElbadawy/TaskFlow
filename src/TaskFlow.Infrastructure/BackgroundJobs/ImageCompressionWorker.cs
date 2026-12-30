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

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var processor = scope.ServiceProvider.GetRequiredService<IMediaProcessor>();
            await processor.RecoverAndDrainPendingAsync(stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Image compression startup backlog drain encountered an error.");
        }

        await foreach (var assetId in _signal.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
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
}
