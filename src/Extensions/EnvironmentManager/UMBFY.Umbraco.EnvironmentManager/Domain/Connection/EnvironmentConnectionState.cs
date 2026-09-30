namespace UMBFY.Umbraco.EnvironmentManager.Domain.Connection;

/// <summary>
/// Non-secret connection metadata and last-known remote probe state for a registered environment.
/// Secrets are never stored on this model.
/// </summary>
public sealed class EnvironmentConnectionState
{
    public static EnvironmentConnectionState Empty { get; } = new(
        AuthenticationType.None,
        credentialReference: null,
        expectedRemoteIdentity: null,
        verifiedRemoteIdentity: null,
        ConnectionStatus.NotConfigured,
        lastCheckedUtc: null,
        lastSuccessfulConnectionUtc: null,
        detectedUmbracoVersion: null,
        detectedPackageVersion: null,
        detectedProtocolVersion: null,
        lastHealthState: null,
        lastStatusDetail: null,
        discoveredCapabilities: Array.Empty<string>());

    public EnvironmentConnectionState(
        AuthenticationType authenticationType,
        string? credentialReference,
        string? expectedRemoteIdentity,
        string? verifiedRemoteIdentity,
        ConnectionStatus status,
        DateTimeOffset? lastCheckedUtc,
        DateTimeOffset? lastSuccessfulConnectionUtc,
        string? detectedUmbracoVersion,
        string? detectedPackageVersion,
        int? detectedProtocolVersion,
        Health.HealthState? lastHealthState,
        string? lastStatusDetail,
        IReadOnlyList<string>? discoveredCapabilities)
    {
        AuthenticationType = authenticationType;
        CredentialReference = string.IsNullOrWhiteSpace(credentialReference) ? null : credentialReference.Trim();
        ExpectedRemoteIdentity = string.IsNullOrWhiteSpace(expectedRemoteIdentity) ? null : expectedRemoteIdentity.Trim();
        VerifiedRemoteIdentity = string.IsNullOrWhiteSpace(verifiedRemoteIdentity) ? null : verifiedRemoteIdentity.Trim();
        Status = status;
        LastCheckedUtc = lastCheckedUtc;
        LastSuccessfulConnectionUtc = lastSuccessfulConnectionUtc;
        DetectedUmbracoVersion = string.IsNullOrWhiteSpace(detectedUmbracoVersion) ? null : detectedUmbracoVersion.Trim();
        DetectedPackageVersion = string.IsNullOrWhiteSpace(detectedPackageVersion) ? null : detectedPackageVersion.Trim();
        DetectedProtocolVersion = detectedProtocolVersion;
        LastHealthState = lastHealthState;
        LastStatusDetail = string.IsNullOrWhiteSpace(lastStatusDetail) ? null : lastStatusDetail.Trim();
        DiscoveredCapabilities = discoveredCapabilities?.ToArray() ?? Array.Empty<string>();
    }

    public AuthenticationType AuthenticationType { get; }

    /// <summary>Opaque reference to a protected credential. Never a secret value.</summary>
    public string? CredentialReference { get; }

    /// <summary>Optional expected remote logical identity configured by the operator.</summary>
    public string? ExpectedRemoteIdentity { get; }

    /// <summary>Last successfully verified remote identity. Not auto-replaced on mismatch.</summary>
    public string? VerifiedRemoteIdentity { get; }

    public ConnectionStatus Status { get; }

    public DateTimeOffset? LastCheckedUtc { get; }

    public DateTimeOffset? LastSuccessfulConnectionUtc { get; }

    public string? DetectedUmbracoVersion { get; }

    public string? DetectedPackageVersion { get; }

    public int? DetectedProtocolVersion { get; }

    public Health.HealthState? LastHealthState { get; }

    public string? LastStatusDetail { get; }

    public IReadOnlyList<string> DiscoveredCapabilities { get; }

    public bool HasCredentialReference => !string.IsNullOrWhiteSpace(CredentialReference);

    public EnvironmentConnectionState WithStatus(
        ConnectionStatus status,
        DateTimeOffset checkedUtc,
        string? detail = null,
        Health.HealthState? healthState = null) =>
        new(
            AuthenticationType,
            CredentialReference,
            ExpectedRemoteIdentity,
            VerifiedRemoteIdentity,
            status,
            checkedUtc,
            LastSuccessfulConnectionUtc,
            DetectedUmbracoVersion,
            DetectedPackageVersion,
            DetectedProtocolVersion,
            healthState ?? LastHealthState,
            detail,
            DiscoveredCapabilities);

    public EnvironmentConnectionState InvalidateForConfigurationChange(DateTimeOffset updatedUtc) =>
        new(
            AuthenticationType,
            CredentialReference,
            ExpectedRemoteIdentity,
            VerifiedRemoteIdentity,
            ConnectionStatus.Unknown,
            updatedUtc,
            LastSuccessfulConnectionUtc,
            detectedUmbracoVersion: null,
            detectedPackageVersion: null,
            detectedProtocolVersion: null,
            lastHealthState: null,
            lastStatusDetail: "Connection configuration changed; re-test required.",
            discoveredCapabilities: Array.Empty<string>());
}
