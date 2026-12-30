using System.Collections.Concurrent;
using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.IntegrationTests.Infrastructure;

/// <summary>In-memory replacement for <see cref="IGoogleTokenValidator"/> in integration tests.</summary>
public sealed class FakeGoogleTokenValidator : IGoogleTokenValidator
{
    private readonly ConcurrentDictionary<string, GoogleUserInfo> _tokens = new();

    public void Register(string token, GoogleUserInfo userInfo) => _tokens[token] = userInfo;

    public Task<GoogleUserInfo?> ValidateAsync(string idToken, CancellationToken cancellationToken = default) =>
        Task.FromResult(_tokens.GetValueOrDefault(idToken));
}
