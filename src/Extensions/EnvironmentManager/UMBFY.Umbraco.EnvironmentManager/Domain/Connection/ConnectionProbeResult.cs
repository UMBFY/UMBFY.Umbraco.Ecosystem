using UMBFY.Umbraco.EnvironmentManager.Domain.Health;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>Outcome of a read-only remote connection probe (identity + health + capabilities).</summary>
public sealed class ConnectionProbeResult
{
    public ConnectionProbeResult(
        ConnectionStatus status,
        string detail,
        RemoteEnvironmentIdentity? remoteIdentity = null,
        ProtocolCompatibility? compatibility = null,
        EnvironmentHealthReport? health = null,
        IReadOnlyList<string>? capabilities = null,
        string? umbracoVersion = null,
        string? packageVersion = null,
        int? protocolVersion = null)
    {
        Status = status;
        Detail = detail;
        RemoteIdentity = remoteIdentity;
        Compatibility = compatibility;
        Health = health;
        Capabilities = capabilities?.ToArray() ?? Array.Empty<string>();
        UmbracoVersion = umbracoVersion;
        PackageVersion = packageVersion;
        ProtocolVersion = protocolVersion;
        CheckedUtc = DateTimeOffset.UtcNow;
    }

    public ConnectionStatus Status { get; }

    public string Detail { get; }

    public RemoteEnvironmentIdentity? RemoteIdentity { get; }

    public ProtocolCompatibility? Compatibility { get; }

    public EnvironmentHealthReport? Health { get; }

    public IReadOnlyList<string> Capabilities { get; }

    public string? UmbracoVersion { get; }

    public string? PackageVersion { get; }

    public int? ProtocolVersion { get; }

    public DateTimeOffset CheckedUtc { get; }

    public bool IsSuccessful =>
        Status is ConnectionStatus.Healthy or ConnectionStatus.Degraded;
}
