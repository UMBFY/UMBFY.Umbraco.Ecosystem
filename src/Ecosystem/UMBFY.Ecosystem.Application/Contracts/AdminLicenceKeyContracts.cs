namespace UMBFY.Ecosystem.Application.Contracts;

/// <summary>The Admin "Licence keys" page: whether signing is configured, what can be issued and what was issued.</summary>
public sealed class AdminLicenceKeysDto
{
    /// <summary>True when a signing key is configured (Key Vault in production).</summary>
    public bool CanIssue { get; init; }

    /// <summary>Why keys cannot be issued, when <see cref="CanIssue"/> is false.</summary>
    public string? Problem { get; init; }

    /// <summary>The signing key id written into keys (packages must ship its public key).</summary>
    public string? KeyId { get; init; }

    /// <summary>Where the private key lives: "Azure Key Vault" or "Development key".</summary>
    public string? SignerDescription { get; init; }

    /// <summary>
    /// Package ids that ship a capability catalogue. A plan can only back an offline key when its
    /// product carries one of these, which is the usual reason <see cref="Plans"/> is empty.
    /// </summary>
    public IReadOnlyList<string> CatalogPackageIds { get; init; } = [];

    public IReadOnlyList<AdminLicenceKeyPlanOptionDto> Plans { get; init; } = [];

    public IReadOnlyList<AdminIssuedLicenceKeyDto> Issued { get; init; } = [];
}

/// <summary>An active plan of a product that licenses features per plan.</summary>
public sealed class AdminLicenceKeyPlanOptionDto
{
    public Guid PlanId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    /// <summary>"Every feature" or "11 of 33 features".</summary>
    public required string FeatureSummary { get; init; }
}

public sealed class IssueAdminLicenceKeyRequest
{
    public Guid PlanId { get; init; }

    public Guid? OrganizationId { get; init; }

    public string? CustomerName { get; init; }

    public IReadOnlyList<string> Domains { get; init; } = [];

    public IReadOnlyList<string>? NonProductionHosts { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }
}

public sealed class AdminIssuedLicenceKeyDto
{
    public Guid Id { get; init; }

    public required string LicenceId { get; init; }

    public required string ProductName { get; init; }

    public required string PlanName { get; init; }

    public string? CustomerName { get; init; }

    public IReadOnlyList<string> Domains { get; init; } = [];

    public IReadOnlyList<string> NonProductionHosts { get; init; } = [];

    public int FeatureCount { get; init; }

    public required string KeyId { get; init; }

    public DateTimeOffset IssuedUtc { get; init; }

    public DateTimeOffset ExpiresUtc { get; init; }

    public string? IssuedByEmail { get; init; }

    public required string LicenceKey { get; init; }
}
