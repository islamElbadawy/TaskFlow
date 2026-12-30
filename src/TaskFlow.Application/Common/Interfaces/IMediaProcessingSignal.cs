namespace TaskFlow.Application.Common.Interfaces;

public interface IMediaProcessingSignal
{
    ValueTask EnqueueAsync(Guid assetId, CancellationToken cancellationToken = default);
    IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken = default);
}
