namespace TaskFlow.Application.Common.Settings;

public sealed class AuthCacheSettings
{
    public const string SectionName = "Auth";

    /// <summary>Seconds to cache validated JWT (userId, securityStamp) checks in memory. Set 0 to disable.</summary>
    public int TokenCheckCacheSeconds { get; set; } = 15;
}
