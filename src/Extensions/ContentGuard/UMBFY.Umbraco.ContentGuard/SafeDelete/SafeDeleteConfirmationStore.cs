using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Policy;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

public interface ISafeDeleteConfirmationStore
{
    void Register(
        Guid userKey,
        Guid targetKey,
        string fingerprint,
        TimeSpan? ttl = null,
        ContentGuardOperation operation = ContentGuardOperation.SafeDelete,
        string? context = null);

    bool TryConsume(
        Guid userKey,
        Guid targetKey,
        string fingerprint,
        ContentGuardOperation operation = ContentGuardOperation.SafeDelete,
        string? context = null);
}

public sealed class MemorySafeDeleteConfirmationStore : ISafeDeleteConfirmationStore
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _tickets = new(StringComparer.Ordinal);
    private readonly IOptionsMonitor<ContentGuardOptions> _options;

    public MemorySafeDeleteConfirmationStore(IOptionsMonitor<ContentGuardOptions> options)
    {
        _options = options;
    }

    public void Register(
        Guid userKey,
        Guid targetKey,
        string fingerprint,
        TimeSpan? ttl = null,
        ContentGuardOperation operation = ContentGuardOperation.SafeDelete,
        string? context = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fingerprint);
        var seconds = operation == ContentGuardOperation.Publish
            ? _options.CurrentValue.PublishGuard.ConfirmationTtlSeconds
            : _options.CurrentValue.SafeDelete.ConfirmationTtlSeconds;
        var lifetime = ttl ?? TimeSpan.FromSeconds(seconds < 30 ? 300 : seconds);
        var key = TicketKey(operation, userKey, targetKey, fingerprint, context);
        _tickets[key] = DateTimeOffset.UtcNow.Add(lifetime);
        PurgeExpired();
    }

    public bool TryConsume(
        Guid userKey,
        Guid targetKey,
        string fingerprint,
        ContentGuardOperation operation = ContentGuardOperation.SafeDelete,
        string? context = null)
    {
        var key = TicketKey(operation, userKey, targetKey, fingerprint, context);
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

    private static string TicketKey(
        ContentGuardOperation operation,
        Guid userKey,
        Guid targetKey,
        string fingerprint,
        string? context) =>
        $"{operation}:{userKey:N}:{targetKey:N}:{context ?? string.Empty}:{fingerprint}";
}
