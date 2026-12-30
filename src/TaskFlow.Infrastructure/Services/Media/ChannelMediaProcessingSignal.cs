using System.Threading.Channels;
using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Infrastructure.Services.Media;

public sealed class ChannelMediaProcessingSignal : IMediaProcessingSignal
{
    private readonly Channel<Guid> _channel = Channel.CreateUnbounded<Guid>(
        new UnboundedChannelOptions { SingleReader = false, SingleWriter = false });

    public ValueTask EnqueueAsync(Guid assetId, CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(assetId, cancellationToken);

    public IAsyncEnumerable<Guid> ReadAllAsync(CancellationToken cancellationToken = default) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
