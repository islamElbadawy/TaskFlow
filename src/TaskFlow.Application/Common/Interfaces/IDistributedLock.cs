namespace TaskFlow.Application.Common.Interfaces;

/// <summary>
/// Non-blocking cross-instance advisory lock. Returns a handle to dispose when acquired,
/// or null when another worker/instance already holds the lock.
/// </summary>
public interface IDistributedLock
{
    Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken cancellationToken = default);
}
