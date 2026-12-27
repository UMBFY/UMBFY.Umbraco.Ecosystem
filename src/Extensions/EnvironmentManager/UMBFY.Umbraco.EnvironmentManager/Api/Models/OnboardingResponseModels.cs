namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

/// <summary>One effective setting with provenance, so the UI can show "from appsettings" and lock the field.</summary>
public sealed class EffectiveSettingResponseModel
{
    public string Key { get; set; } = string.Empty;

    public object? Value { get; set; }

    public string Source { get; set; } = string.Empty;

    public string SourceLabel { get; set; } = string.Empty;

    public bool IsEditable { get; set; }
}

/// <summary>Everything the Settings screen needs in one request.</summary>
public sealed class LocalSettingsResponseModel
{
    public string? DisplayName { get; set; }

    public string LocalIdentity { get; set; } = string.Empty;

    public string LocalEnvironmentType { get; set; } = string.Empty;

    public string? NodeInstanceIdentity { get; set; }

    public bool AllowHttpForLocalhost { get; set; }

    public bool AllowPrivateNetworkEndpoints { get; set; }

    public int ConnectionTimeoutSeconds { get; set; }

    public int SnapshotRetentionCount { get; set; }

    public bool RequireConfirmedClusterTopologyForMutation { get; set; }

    /// <summary>Whether other sites may deploy to this one.</summary>
    public bool AllowInboundDeployments { get; set; }

    /// <summary>Whether whoever asked for a deployment may approve it too.</summary>
    public bool RequesterCanApproveOwnPlan { get; set; }

    /// <summary>Direct, Confirm or Approval, per environment type.</summary>
    public IReadOnlyDictionary<string, string> DeploymentRules { get; set; } = new Dictionary<string, string>();

    /// <summary>Identity to offer a site that has not been named yet.</summary>
    public string SuggestedIdentity { get; set; } = string.Empty;

    /// <summary>Selectable environment types.</summary>
    public IReadOnlyList<string> EnvironmentTypes { get; set; } = Array.Empty<string>();

    /// <summary>Per-key provenance for the whole section.</summary>
    public IReadOnlyList<EffectiveSettingResponseModel> Settings { get; set; } = Array.Empty<EffectiveSettingResponseModel>();

    public DateTimeOffset? UpdatedUtc { get; set; }

    public string? UpdatedBy { get; set; }

    /// <summary>True when a read-only inbound key exists. Never the key itself.</summary>
    public bool HasInboundReadKey { get; set; }

    /// <summary>True when an inbound key that can deploy exists (configured or generated). Never the key itself.</summary>
    public bool HasInboundKey { get; set; }
}

/// <summary>
/// Settings an administrator submits. Omitted (null) members are left unchanged; an empty string clears a text value.
/// </summary>
public sealed class SaveLocalSettingsRequestModel
{
    public string? DisplayName { get; set; }

    public string? LocalIdentity { get; set; }

    public string? LocalEnvironmentType { get; set; }

    public string? NodeInstanceIdentity { get; set; }

    public bool? AllowHttpForLocalhost { get; set; }

    public bool? AllowPrivateNetworkEndpoints { get; set; }

    public int? ConnectionTimeoutSeconds { get; set; }

    public int? SnapshotRetentionCount { get; set; }

    public bool? RequireConfirmedClusterTopologyForMutation { get; set; }

    public bool? AllowInboundDeployments { get; set; }

    public bool? RequesterCanApproveOwnPlan { get; set; }

    /// <summary>Only the types to change.</summary>
    public Dictionary<string, string>? DeploymentRules { get; set; }
}

/// <summary>Issued pairing code. The code embeds a live credential — show once, never log it.</summary>
public sealed class PairingCodeResponseModel
{
    public string Code { get; set; } = string.Empty;

    public string Identity { get; set; } = string.Empty;

    public string EnvironmentType { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = string.Empty;

    public DateTimeOffset ExpiresUtc { get; set; }

    public string CredentialReference { get; set; } = string.Empty;

    public IReadOnlyList<string> Warnings { get; set; } = Array.Empty<string>();
}

public sealed class IssuePairingCodeRequestModel
{
    /// <summary>Public base URL peers should call. Defaults to this request's origin.</summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Whether the code lets the other site deploy here, not just compare. Also makes this site accept deployments.
    /// </summary>
    public bool AllowDeployments { get; set; }

    /// <summary>Validity window in minutes (1–1440). Defaults to 60.</summary>
    public int? LifetimeMinutes { get; set; }
}

public sealed class RedeemPairingCodeRequestModel
{
    public string Code { get; set; } = string.Empty;

    public string? Name { get; set; }

    /// <summary>Also create a promotion route from this environment to the paired one.</summary>
    public bool CreateRouteFromLocal { get; set; }

    /// <summary>Also create a promotion route from the paired environment to this one.</summary>
    public bool CreateRouteToLocal { get; set; }
}

public sealed class PairingRedeemResponseModel
{
    public EnvironmentResponseModel? Environment { get; set; }

    public ConnectionProbeResponseModel? Probe { get; set; }

    public bool ReplacedExisting { get; set; }

    public IReadOnlyList<Guid> RouteIds { get; set; } = Array.Empty<Guid>();
}

public sealed class ReadinessCheckResponseModel
{
    public string Id { get; set; } = string.Empty;

    public string Category { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Status { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;

    public string? FixHint { get; set; }

    public string? FixPath { get; set; }

    public string? DocsPath { get; set; }

    public bool IsBlocking { get; set; }
}

public sealed class ReadinessReportResponseModel
{
    public bool IsReady { get; set; }

    public string Headline { get; set; } = string.Empty;

    public string WorstStatus { get; set; } = string.Empty;

    public int PassCount { get; set; }

    public int WarnCount { get; set; }

    public int FailCount { get; set; }

    public DateTimeOffset GeneratedUtc { get; set; }

    public IReadOnlyList<ReadinessCheckResponseModel> Checks { get; set; } = Array.Empty<ReadinessCheckResponseModel>();
}
