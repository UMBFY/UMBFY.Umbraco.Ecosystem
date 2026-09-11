using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Infrastructure;

/// <summary>
/// Shared Redis multiplexer for Collaboration presence and SignalR scale-out.
/// Connects lazily; outages degrade Collaboration without taking down Umbraco.
/// </summary>
public interface ICollaborationRedisConnection : ICollaborationDistributedStatus
{
    string KeyPrefix { get; }

    string NodeId { get; }

    /// <summary>Returns null when Redis is unavailable or distributed mode is off.</summary>
    IDatabase? TryGetDatabase();

    IConnectionMultiplexer? TryGetMultiplexer();
}

public sealed class CollaborationRedisConnection : ICollaborationRedisConnection, IDisposable
{
    private readonly DistributedCollaborationOptions _options;
    private readonly IConfiguration _configuration;
    private readonly ILogger<CollaborationRedisConnection> _logger;
    private readonly object _gate = new();
    private readonly string _nodeId = CreateNodeId();
    private ConnectionMultiplexer? _multiplexer;
    private bool _connectAttempted;
    private bool _unavailableLogged;
    private DateTimeOffset _nextConnectAttemptUtc = DateTimeOffset.MinValue;
    private int _connectFailureCount;

    public CollaborationRedisConnection(
        IOptions<DistributedCollaborationOptions> options,
        IConfiguration configuration,
        ILogger<CollaborationRedisConnection> logger)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _options.Validate();
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        KeyPrefix = NormalizePrefix(_options.InstanceName ?? _options.KeyPrefix);
    }

    public bool IsDistributedEnabled => _options.Enabled;

    public bool IsStoreReachable
    {
        get
        {
            try
            {
                return TryGetMultiplexer()?.IsConnected == true;
            }
            catch
            {
                return false;
            }
        }
    }

    public string KeyPrefix { get; }

    public string NodeId => _nodeId;

    public IDatabase? TryGetDatabase()
    {
        IConnectionMultiplexer? multiplexer = TryGetMultiplexer();
        if (multiplexer is null || !multiplexer.IsConnected)
        {
            return null;
        }

        try
        {
            return multiplexer.GetDatabase();
        }
        catch (Exception ex) when (IsRedisFailure(ex))
        {
            LogUnavailable(ex);
            return null;
        }
    }

    public IConnectionMultiplexer? TryGetMultiplexer()
    {
        if (!_options.Enabled)
        {
            return null;
        }

        lock (_gate)
        {
            if (_multiplexer is { IsConnected: true })
            {
                return _multiplexer;
            }

            if (_multiplexer is not null)
            {
                // Multiplexer reconnects in background; expose when possible.
                return _multiplexer.IsConnected ? _multiplexer : null;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (_connectAttempted && now < _nextConnectAttemptUtc)
            {
                return null;
            }

            _connectAttempted = true;
            string? connectionString = ResolveConnectionString();
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                ScheduleBackoff(now);
                LogUnavailable(null);
                return null;
            }

            try
            {
                ConfigurationOptions config = ConfigurationOptions.Parse(connectionString);
                config.AbortOnConnectFail = false;
                config.ConnectRetry = 3;
                config.ConnectTimeout = 5000;
                // Do not log connection string (may contain credentials).
                _multiplexer = ConnectionMultiplexer.Connect(config);
                _connectFailureCount = 0;
                _nextConnectAttemptUtc = DateTimeOffset.MinValue;
                _unavailableLogged = false;
                _logger.LogInformation(
                    "UMBFY Collaboration Redis connection established for distributed presence (prefix {KeyPrefix}).",
                    KeyPrefix);
                return _multiplexer;
            }
            catch (Exception ex) when (IsRedisFailure(ex))
            {
                ScheduleBackoff(now);
                LogUnavailable(ex);
                return null;
            }
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _multiplexer?.Dispose();
            _multiplexer = null;
        }
    }

    internal string? ResolveConnectionString()
    {
        if (!string.IsNullOrWhiteSpace(_options.ConnectionString))
        {
            return _options.ConnectionString.Trim();
        }

        if (!string.IsNullOrWhiteSpace(_options.ConnectionStringName))
        {
            string? named = _configuration.GetConnectionString(_options.ConnectionStringName);
            if (!string.IsNullOrWhiteSpace(named))
            {
                return named.Trim();
            }
        }

        return null;
    }

    private void ScheduleBackoff(DateTimeOffset now)
    {
        _connectFailureCount = Math.Min(_connectFailureCount + 1, 6);
        // 1s, 2s, 4s, 8s, 16s, 32s — avoids hot retry loops on persistent outage.
        int seconds = 1 << (_connectFailureCount - 1);
        _nextConnectAttemptUtc = now.AddSeconds(seconds);
    }

    private void LogUnavailable(Exception? ex)
    {
        if (_unavailableLogged)
        {
            return;
        }

        _unavailableLogged = true;
        if (ex is null)
        {
            _logger.LogWarning(
                "UMBFY Collaboration distributed mode is enabled but Redis is not configured. Collaboration will degrade until a connection string is available.");
        }
        else
        {
            _logger.LogWarning(
                ex,
                "UMBFY Collaboration Redis is unavailable. Collaboration will degrade; Umbraco content operations continue.");
        }
    }

    private static string NormalizePrefix(string prefix)
    {
        string trimmed = string.IsNullOrWhiteSpace(prefix) ? "umbfy:collaboration:" : prefix.Trim();
        return trimmed.EndsWith(":", StringComparison.Ordinal) ? trimmed : trimmed + ":";
    }

    internal static bool IsRedisFailure(Exception ex) =>
        ex is RedisException
            or RedisTimeoutException
            or TimeoutException
            or ObjectDisposedException
            or IOException;

    private static string CreateNodeId()
    {
        string raw = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        return raw.Length <= 64 ? raw : raw[..64];
    }
}
