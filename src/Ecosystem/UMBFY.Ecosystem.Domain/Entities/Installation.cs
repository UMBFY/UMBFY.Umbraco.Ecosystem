using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class Installation
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid InstallationKey { get; set; }

    public string? DisplayName { get; set; }

    public string? Domain { get; set; }

    public InstallationEnvironment Environment { get; set; } = InstallationEnvironment.Unknown;

    public string? UmbracoVersion { get; set; }

    public string? HubVersion { get; set; }

    public InstallationStatus Status { get; set; } = InstallationStatus.Active;

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? LastSeenUtc { get; set; }

    public required string CredentialHash { get; set; }

    public required string CredentialSalt { get; set; }

    public bool CredentialRevoked { get; set; }

    public Organization? Organization { get; set; }

    public ICollection<InstallationPackage> Packages { get; set; } = new List<InstallationPackage>();

    public bool CanAuthenticate =>
        (Status == InstallationStatus.Active || Status == InstallationStatus.PendingClaim)
        && !CredentialRevoked;
}
