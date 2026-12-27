namespace UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

/// <summary>
/// Administrator-editable local settings persisted in the package database.
/// Every member is nullable: <c>null</c> means "not set here", so <c>appsettings.json</c>
/// (or the built-in default) stays authoritative for that member.
/// </summary>
public sealed record LocalSettings
{
    public static LocalSettings Empty { get; } = new();

    /// <summary>Friendly label for this installation shown in the backoffice.</summary>
    public string? DisplayName { get; init; }

    /// <summary>Stable logical identity advertised to remote peers.</summary>
    public string? LocalIdentity { get; init; }

    /// <summary>Explicit environment type for this installation.</summary>
    public string? LocalEnvironmentType { get; init; }

    /// <summary>Optional stable per-node identity for load-balanced instances.</summary>
    public string? NodeInstanceIdentity { get; init; }

    public bool? AllowHttpForLocalhost { get; init; }

    public bool? AllowPrivateNetworkEndpoints { get; init; }

    public int? ConnectionTimeoutSeconds { get; init; }

    public int? SnapshotRetentionCount { get; init; }

    public bool? RequireConfirmedClusterTopologyForMutation { get; init; }

    public bool? AllowInboundDeployments { get; init; }

    public bool? RequesterCanApproveOwnPlan { get; init; }

    /// <summary>Rule per environment type, by name. A type that is not listed is not set here.</summary>
    public IReadOnlyDictionary<string, string>? DeploymentRules { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; } = DateTimeOffset.UnixEpoch;

    public string? UpdatedBy { get; init; }

    public bool HasAnyValue =>
        DisplayName is not null
        || LocalIdentity is not null
        || LocalEnvironmentType is not null
        || NodeInstanceIdentity is not null
        || AllowHttpForLocalhost is not null
        || AllowPrivateNetworkEndpoints is not null
        || ConnectionTimeoutSeconds is not null
        || SnapshotRetentionCount is not null
        || RequireConfirmedClusterTopologyForMutation is not null
        || AllowInboundDeployments is not null
        || RequesterCanApproveOwnPlan is not null
        || DeploymentRules is { Count: > 0 };
}

/// <summary>Where an effective setting value came from.</summary>
public enum SettingSource
{
    /// <summary>Package default — nothing configured anywhere.</summary>
    Default = 0,

    /// <summary>Explicitly present in configuration (appsettings / env vars / user-secrets).</summary>
    Configuration = 1,

    /// <summary>Saved from the backoffice into the package database.</summary>
    Database = 2,
}

/// <summary>One effective setting value plus provenance, so the UI can explain itself.</summary>
/// <param name="Key">Configuration key relative to the options section, e.g. <c>LocalIdentity</c>.</param>
/// <param name="Value">The effective value in use right now.</param>
/// <param name="Source">Where <paramref name="Value" /> came from.</param>
/// <param name="IsEditable">False when configuration pins the value, so the UI disables the field.</param>
public sealed record EffectiveSetting(string Key, object? Value, SettingSource Source, bool IsEditable)
{
    public string SourceLabel => Source switch
    {
        SettingSource.Configuration => "appsettings / environment",
        SettingSource.Database => "backoffice",
        _ => "package default",
    };
}
