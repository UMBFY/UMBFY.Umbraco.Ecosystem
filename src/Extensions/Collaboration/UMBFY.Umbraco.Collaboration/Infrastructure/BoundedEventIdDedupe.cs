using System.Collections.Concurrent;

namespace UMBFY.Umbraco.Collaboration.Infrastructure;

/// <summary>
/// Bounded, TTL-based EventId set to suppress duplicate collaboration toasts/warnings.
/// </summary>
public sealed class BoundedEventIdDedupe
{
    private readonly ConcurrentDictionary<string, long> _seen = new(StringComparer.Ordinal);
    private readonly TimeSpan _ttl;
    private readonly int _capacity;
    private long _lastPruneTicks;

    public BoundedEventIdDedupe(TimeSpan ttl, int capacity = 2048)
    {
        if (ttl <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(ttl));
        }

        if (capacity < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        _ttl = ttl;
        _capacity = capacity;
    }

    /// <summary>Returns true when this id should be processed (first observation).</summary>
    public bool TryObserve(string? eventId, TimeProvider? timeProvider = null)
    {
        if (string.IsNullOrWhiteSpace(eventId))
        {
            return true;
        }

        TimeProvider clock = timeProvider ?? TimeProvider.System;
        long now = clock.GetUtcNow().UtcTicks;
        PruneIfNeeded(now);

        long expiresAt = now + _ttl.Ticks;
        if (_seen.TryAdd(eventId, expiresAt))
        {
            if (_seen.Count > _capacity)
            {
                Prune(now, force: true);
            }

            return true;
        }

        if (_seen.TryGetValue(eventId, out long existing) && existing >= now)
        {
            return false;
        }

        _seen[eventId] = expiresAt;
        return true;
    }

    private void PruneIfNeeded(long now)
    {
        long last = Interlocked.Read(ref _lastPruneTicks);
        if (now - last < TimeSpan.FromSeconds(5).Ticks)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _lastPruneTicks, now, last) == last)
        {
            Prune(now, force: false);
        }
    }

    private void Prune(long now, bool force)
    {
        foreach (KeyValuePair<string, long> pair in _seen)
        {
            if (pair.Value < now)
            {
                _seen.TryRemove(pair.Key, out _);
            }
        }

        if (!force || _seen.Count <= _capacity)
        {
            return;
        }

        foreach (KeyValuePair<string, long> pair in _seen.OrderBy(static p => p.Value).Take(_seen.Count - _capacity))
        {
            _seen.TryRemove(pair.Key, out _);
        }
    }
}
