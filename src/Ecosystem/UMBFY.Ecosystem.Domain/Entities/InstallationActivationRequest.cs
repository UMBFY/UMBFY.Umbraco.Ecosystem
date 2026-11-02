using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>
/// Short-lived Hub → Portal connection handshake. Stores only a hash of the raw activation code.
/// </summary>
public sealed class InstallationActivationRequest
{
    public Guid Id { get; set; }

    /// <summary>SHA-256 hash of the opaque activation code (never store raw).</summary>
    public required string CodeHash { get; set; }

    public Guid InstallationId { get; set; }

    public Installation? Installation { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public DateTimeOffset? ConsumedUtc { get; set; }

    public InstallationActivationStatus Status { get; set; } = InstallationActivationStatus.Pending;

    public string? DisplayName { get; set; }

    public string? Domain { get; set; }

    public InstallationEnvironment? Environment { get; set; }

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    /// <summary>Opaque nonce bound to this request for replay defense.</summary>
    public required string Nonce { get; set; }

    public bool IsPending(DateTimeOffset utcNow) =>
        Status == InstallationActivationStatus.Pending
        && ConsumedUtc is null
        && ExpiresUtc > utcNow;
}
