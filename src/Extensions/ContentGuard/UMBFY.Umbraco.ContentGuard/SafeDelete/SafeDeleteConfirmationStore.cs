using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

public interface ISafeDeleteConfirmationStore
{
    void Register(Guid userKey, Guid targetKey, string fingerprint, TimeSpan? ttl = null);

    bool TryConsume(Guid userKey, Guid targetKey, string fingerprint);
}

public sealed class MemorySafeDeleteConfirmationStore : ISafeDeleteConfirmationStore
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _tickets = new(StringComparer.Ordinal);
    private readonly IOptionsMonitor<ContentGuardOptions> _options;

    public MemorySafeDeleteConfirmationStore(IOptionsMonitor<ContentGuardOptions> options)
    {
        _options = options;
    }

    public void Register(Guid userKey, Guid targetKey, string fingerprint, TimeSpan? ttl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        var seconds = _options.CurrentValue.SafeDelete.ConfirmationTtlSeconds;
        var lifetime = ttl ?? TimeSpan.FromSeconds(seconds < 30 ? 300 : seconds);
        var key = TicketKey(userKey, targetKey, fingerprint);
        _tickets[key] = DateTimeOffset.UtcNow.Add(lifetime);
        PurgeExpired();
    }

    public bool TryConsume(Guid userKey, Guid targetKey, string fingerprint)
    {
        var key = TicketKey(userKey, targetKey, fingerprint);
        if (!_tickets.TryRemove(key, out var expires))
            return false;

        return expires >= DateTimeOffset.UtcNow;
    }

    private void PurgeExpired()
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var pair in _tickets)
        {
            if (pair.Value < now)
                _tickets.TryRemove(pair.Key, out _);
        }
    }

    private static string TicketKey(Guid userKey, Guid targetKey, string fingerprint) =>
        $"{userKey:N}:{targetKey:N}:{fingerprint}";
}
