using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Domain.Enums;
using TaskFlow.Infrastructure.Data.Context;

namespace TaskFlow.Infrastructure.Services.Media;

public sealed class MediaProcessor : IMediaProcessor
{
    private readonly ApplicationDbContext _db;
    private readonly IMediaStorage _storage;
    private readonly IImageProcessor _imageProcessor;
    private readonly ILogger<MediaProcessor> _logger;

    public MediaProcessor(
        ApplicationDbContext db,
        IMediaStorage storage,
        IImageProcessor imageProcessor,
        ILogger<MediaProcessor> logger)
    {
        _db = db;
        _storage = storage;
        _imageProcessor = imageProcessor;
        _logger = logger;
    }

    public async Task ProcessAssetAsync(Guid assetId, CancellationToken cancellationToken = default)
    {
        var claimed = await _db.MediaAssets
            .Where(a => a.Id == assetId && a.ProcessingStatus == MediaProcessingStatus.Pending)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.ProcessingStatus, MediaProcessingStatus.Processing)
                .SetProperty(a => a.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

        if (claimed == 0)
            return;

        var asset = await _db.MediaAssets.FindAsync([assetId], cancellationToken);
        if (asset is null)
            return;

        await _db.Entry(asset).ReloadAsync(cancellationToken);
        var tempPath = asset.PendingTempPath;

        try
        {
            var rawBytes = await _storage.ReadRawTempAsync(tempPath, cancellationToken);
            if (rawBytes is null || rawBytes.Length == 0)
            {
                asset.MarkFailed("Temporary upload file was missing.");
                await _db.SaveChangesAsync(CancellationToken.None);
                return;
            }

            var processed = await _imageProcessor.ProcessAsync(rawBytes, asset.Kind, cancellationToken);
            var folder = asset.Kind == MediaAssetKind.UserAvatar ? "avatars" : "attachments";
            var fullKey = $"{folder}/{asset.Id:N}.webp";
            var thumbKey = $"thumbs/{asset.Id:N}.webp";

            await _storage.SaveObjectAsync(fullKey, processed.FullWebpBytes, cancellationToken);
            await _storage.SaveObjectAsync(thumbKey, processed.ThumbWebpBytes, cancellationToken);

            asset.MarkReady(
                fullKey,
                thumbKey,
                processed.FullWebpBytes.Length,
                processed.Width,
                processed.Height,
                processed.Sha256Hex,
                "image/webp");
            await _db.SaveChangesAsync(CancellationToken.None);

            _logger.LogInformation(
                "Compressed {Kind} media {AssetId}: {RawBytes}B -> {WebpBytes}B ({Width}x{Height} WebP)",
                asset.Kind, asset.Id, asset.UploadedSizeBytes, processed.FullWebpBytes.Length,
                processed.Width, processed.Height);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            asset.ProcessingStatus = MediaProcessingStatus.Pending;
            await _db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        catch (Exception ex)
        {
            asset.MarkFailed("Image processing failed.");
            await _db.SaveChangesAsync(CancellationToken.None);
            _logger.LogWarning(ex, "Failed to process media asset {AssetId}.", assetId);
        }
        finally
        {
            if (asset.ProcessingStatus is MediaProcessingStatus.Ready or MediaProcessingStatus.Failed)
            {
                using var cleanupCts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                await _storage.TryDeleteRawTempAsync(tempPath, cleanupCts.Token);
            }
        }
    }

    public async Task RecoverAndDrainPendingAsync(CancellationToken cancellationToken = default)
    {
        var staleBefore = DateTime.UtcNow.AddMinutes(-5);
        await _db.MediaAssets
            .Where(a => a.ProcessingStatus == MediaProcessingStatus.Processing && (a.UpdatedAt ?? a.CreatedAt) < staleBefore)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.ProcessingStatus, MediaProcessingStatus.Pending)
                .SetProperty(a => a.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

        const int batchSize = 100;
        while (!cancellationToken.IsCancellationRequested)
        {
            var pendingIds = await _db.MediaAssets
                .AsNoTracking()
                .Where(a => a.ProcessingStatus == MediaProcessingStatus.Pending && a.IsImage)
                .OrderBy(a => a.CreatedAt)
                .Select(a => a.Id)
                .Take(batchSize)
                .ToListAsync(cancellationToken);

            if (pendingIds.Count == 0)
                break;

            foreach (var id in pendingIds)
                await ProcessAssetAsync(id, cancellationToken);

            _db.ChangeTracker.Clear();

            if (pendingIds.Count < batchSize)
                break;
        }
    }
}
