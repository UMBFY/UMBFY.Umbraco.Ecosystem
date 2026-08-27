using System.Collections.Concurrent;

namespace UMBFY.Umbraco.Collaboration.Realtime;

public interface ICollaborationHubThrottle
{
    bool TryAllow(string connectionId, string operation, TimeSpan minInterval);
}

/// <summary>
/// Lightweight per-connection throttle for hub methods. Never bypasses authorization.
/// </summary>
public sealed class CollaborationHubThrottle : ICollaborationHubThrottle
{
    private readonly ConcurrentDictionary<string, long> _lastAllowedTicks = new(StringComparer.Ordinal);
    private readonly TimeProvider _timeProvider;

    public CollaborationHubThrottle(TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public bool TryAllow(string connectionId, string operation, TimeSpan minInterval)
    {
        if (string.IsNullOrWhiteSpace(connectionId) || string.IsNullOrWhiteSpace(operation))
        {
            return false;
        }

        if (minInterval <= TimeSpan.Zero)
        {
            return true;
        }

        string key = connectionId + "|" + operation;
        long now = _timeProvider.GetUtcNow().UtcTicks;
        long minDelta = minInterval.Ticks;

        while (true)
        {
            if (!_lastAllowedTicks.TryGetValue(key, out long previous))
            {
                if (_lastAllowedTicks.TryAdd(key, now))
                {
                    return true;
                }

                continue;
            }

            if (now - previous < minDelta)
            {
                return false;
            }

            if (_lastAllowedTicks.TryUpdate(key, now, previous))
            {
                return true;
            }
        }
    }
}

/// <summary>Test/dev helper — production DI uses <see cref="CollaborationHubThrottle"/>.</summary>
public sealed class NullCollaborationHubThrottle : ICollaborationHubThrottle
{
    public bool TryAllow(string connectionId, string operation, TimeSpan minInterval) => true;
}
