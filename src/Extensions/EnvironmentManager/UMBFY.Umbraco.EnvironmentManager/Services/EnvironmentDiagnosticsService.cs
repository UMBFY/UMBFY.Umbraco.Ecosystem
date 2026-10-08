using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

public sealed class EnvironmentDiagnosticsService : IEnvironmentDiagnosticsService
{
    private readonly IEnvironmentRegistry _registry;
    private readonly IEnvironmentCapabilityCatalog _capabilities;
    private readonly ISnapshotStore _snapshots;

    public EnvironmentDiagnosticsService(
        IEnvironmentRegistry registry,
        IEnvironmentCapabilityCatalog capabilities,
        ISnapshotStore snapshots)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _capabilities = Ensure.NotNull(capabilities, nameof(capabilities));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
    }

    public async Task<EnvironmentDiagnostics?> GetAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ManagedEnvironment? env = await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false);
        if (env is null)
        {
            return null;
        }

        EnvironmentCapabilitySet discovered = await _capabilities.GetAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);
        EnvironmentCapabilitySet local = EnvironmentCapabilityCatalog.CreateEnv12Set(environmentId);

        EnvironmentConnectionState c = env.Connection;
        string? detail = c.LastStatusDetail;

        var connection = new DiagnosticCheck(
            available: c.Status is ConnectionStatus.Healthy or ConnectionStatus.Degraded,
            status: c.Status.ToString(),
            message: detail);

        var authentication = new DiagnosticCheck(
            available: c.AuthenticationType != AuthenticationType.None && c.HasCredentialReference,
            status: c.AuthenticationType.ToString(),
            message: c.HasCredentialReference
                ? $"Credential reference present ({c.CredentialReference})."
                : "No credential reference configured.");

        bool identityOk = !string.IsNullOrWhiteSpace(c.VerifiedRemoteIdentity)
            && (string.IsNullOrWhiteSpace(c.ExpectedRemoteIdentity)
                || string.Equals(c.ExpectedRemoteIdentity, c.VerifiedRemoteIdentity, StringComparison.Ordinal));

        var identity = new DiagnosticCheck(
            available: identityOk,
            status: identityOk ? "Matched" : (c.Status == ConnectionStatus.IdentityMismatch ? "Mismatch" : "Unknown"),
            message: c.VerifiedRemoteIdentity is null
                ? "No verified remote identity yet."
                : $"Verified={c.VerifiedRemoteIdentity}; Expected={c.ExpectedRemoteIdentity ?? "(none)"}");

        var protocol = new DiagnosticCheck(
            available: c.DetectedProtocolVersion is not null,
            status: c.DetectedProtocolVersion?.ToString() ?? "Unknown",
            message: c.DetectedProtocolVersion is null
                ? "Protocol version not detected; probe required."
                : $"Detected protocol v{c.DetectedProtocolVersion}; Umbraco={c.DetectedUmbracoVersion ?? "?"}; Package={c.DetectedPackageVersion ?? "?"}");

        var latestSnap = await _snapshots.GetLatestSuccessfulAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);
        var snapshot = new DiagnosticCheck(
            available: latestSnap is not null || discovered.Supports(EnvironmentCapabilityKind.Snapshot),
            status: latestSnap is null ? "NoSnapshot" : "Ready",
            message: latestSnap is null
                ? (discovered.Supports(EnvironmentCapabilityKind.Snapshot)
                    ? "Snapshot capability present; no successful snapshot yet."
                    : "Snapshot capability not discovered.")
                : $"Latest snapshot {latestSnap.SnapshotId:D} at {latestSnap.CapturedUtc:O} ({latestSnap.ItemCount} items).");

        var promotion = CapabilityCheck(discovered, EnvironmentCapabilityKind.Promotion, "Promotion");
        var verification = CapabilityCheck(discovered, EnvironmentCapabilityKind.Verification, "Verification");
        var recovery = CapabilityCheck(discovered, EnvironmentCapabilityKind.Recovery, "Recovery");

        return new EnvironmentDiagnostics(
            environmentId,
            connection,
            authentication,
            identity,
            protocol,
            snapshot,
            promotion,
            verification,
            recovery,
            discovered.Capabilities.Where(x => x.IsAvailable).Select(x => x.Kind.ToString()).ToArray(),
            EnvironmentCapabilityCatalog.LocalCapabilityNames);
    }

    private static DiagnosticCheck CapabilityCheck(
        EnvironmentCapabilitySet set,
        EnvironmentCapabilityKind kind,
        string label)
    {
        bool available = set.Supports(kind);
        return new DiagnosticCheck(
            available,
            available ? "Available" : "Unavailable",
            available
                ? $"{label} capability present."
                : set.Capabilities.Count == 0
                    ? $"{label} capability unknown (no discovery yet)."
                    : $"{label} capability not advertised by remote.");
    }
}
