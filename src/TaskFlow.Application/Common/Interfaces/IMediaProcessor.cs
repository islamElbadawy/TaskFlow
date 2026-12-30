namespace TaskFlow.Application.Common.Interfaces;

public interface IMediaProcessor
{
    Task ProcessAssetAsync(Guid assetId, CancellationToken cancellationToken = default);
    Task RecoverAndDrainPendingAsync(CancellationToken cancellationToken = default);
}
