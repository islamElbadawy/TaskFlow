using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Settings;

namespace TaskFlow.Infrastructure.Services;

public sealed class MemoryUserAuthCache : IUserAuthCache
{
    private readonly IMemoryCache _cache;
    private readonly IOptions<AuthCacheSettings> _settings;

    public MemoryUserAuthCache(IMemoryCache cache, IOptions<AuthCacheSettings> settings)
    {
        _cache = cache;
        _settings = settings;
    }

    public async Task<bool> IsTokenValidAsync(
        Guid userId,
        Guid securityStamp,
        Func<CancellationToken, Task<bool>> validateFromDb,
        CancellationToken cancellationToken = default)
    {
        var ttlSeconds = _settings.Value.TokenCheckCacheSeconds;
        if (ttlSeconds <= 0)
            return await validateFromDb(cancellationToken);

        var key = BuildKey(userId);
        if (_cache.TryGetValue<Guid>(key, out var cachedStamp) && cachedStamp == securityStamp)
            return true;

        var isValid = await validateFromDb(cancellationToken);
        if (isValid)
            _cache.Set(key, securityStamp, TimeSpan.FromSeconds(ttlSeconds));

        return isValid;
    }

    public void Invalidate(Guid userId) => _cache.Remove(BuildKey(userId));

    private static string BuildKey(Guid userId) => $"auth:valid:{userId:N}";
}
