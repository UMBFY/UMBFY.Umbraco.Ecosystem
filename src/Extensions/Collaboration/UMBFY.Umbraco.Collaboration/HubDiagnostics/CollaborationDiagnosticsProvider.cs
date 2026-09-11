using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Collaboration.HubDiagnostics;

/// <summary>
/// Collaboration diagnostics for Hub. Never exposes Redis connection strings or other secrets.
/// </summary>
public sealed class CollaborationDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IOptionsMonitor<CollaborationOptions> _options;
    private readonly ICollaborationRedisConnection _redis;

    public CollaborationDiagnosticsProvider(
        IOptionsMonitor<CollaborationOptions> options,
        ICollaborationRedisConnection redis)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _redis = redis ?? throw new ArgumentNullException(nameof(redis));
    }

    public string PackageId => CollaborationConstants.PackageId;

    public bool HasDiagnostics => true;

    public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        CollaborationOptions current = _options.CurrentValue;
        string version = UmbfyPackageVersion.FromType(typeof(CollaborationDiagnosticsProvider));

        bool redisConfigured = !string.IsNullOrWhiteSpace(current.Distributed.ConnectionString)
            || !string.IsNullOrWhiteSpace(current.Distributed.ConnectionStringName);

        bool redisReachable = false;
        try
        {
            redisReachable = _redis.TryGetMultiplexer()?.IsConnected == true;
        }
        catch
        {
            redisReachable = false;
        }

        return Task.FromResult(new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "Collaboration",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                Entry("package.version", "Package version", version),
                Entry("enabled", "Enabled", current.Enabled ? "true" : "false"),
                Entry("distributed.enabled", "Distributed enabled", current.Distributed.Enabled ? "true" : "false"),
                Entry("distributed.configured", "Distributed store configured", redisConfigured ? "yes" : "no"),
                Entry("distributed.reachable", "Distributed store reachable", redisReachable ? "yes" : "no"),
                Entry(
                    "presence.heartbeatIntervalSeconds",
                    "Presence heartbeat interval (seconds)",
                    ((int)current.Presence.HeartbeatInterval.TotalSeconds).ToString()),
                Entry(
                    "presence.awayAfterSeconds",
                    "Presence away after (seconds)",
                    ((int)current.Presence.AwayAfter.TotalSeconds).ToString()),
                Entry(
                    "presence.sessionExpiresAfterSeconds",
                    "Presence session expires after (seconds)",
                    ((int)current.Presence.SessionExpiresAfter.TotalSeconds).ToString()),
                Entry(
                    "presence.cleanupIntervalSeconds",
                    "Presence cleanup interval (seconds)",
                    ((int)current.Presence.CleanupInterval.TotalSeconds).ToString()),
                Entry(
                    "privacy.showResourceNames",
                    "Privacy show resource names",
                    current.Privacy.ShowResourceNames ? "true" : "false"),
                Entry(
                    "privacy.showEditingState",
                    "Privacy show editing state",
                    current.Privacy.ShowEditingState ? "true" : "false"),
            ],
        });
    }

    private static UmbfyDiagnosticsEntry Entry(string key, string label, string value) =>
        new()
        {
            Key = key,
            Label = label,
            Value = value,
            Sensitivity = UmbfyDiagnosticsSensitivity.Public,
        };
}
