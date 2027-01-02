namespace TaskFlow.Application.Common.Interfaces;

/// <summary>Caches validated (userId, securityStamp) checks briefly to avoid a DB lookup on every HTTP request.</summary>
public interface IUserAuthCache
{
    Task<bool> IsTokenValidAsync(
        Guid userId,
        Guid securityStamp,
        Func<CancellationToken, Task<bool>> validateFromDb,
        CancellationToken cancellationToken = default);

    void Invalidate(Guid userId);
}
