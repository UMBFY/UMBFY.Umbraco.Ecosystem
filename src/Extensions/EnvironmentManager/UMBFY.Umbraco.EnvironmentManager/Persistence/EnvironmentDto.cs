using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Package-owned environment metadata and non-secret connection state.
/// Secrets are never stored in this table.
/// </summary>
[TableName(EnvironmentManagerConstants.EnvironmentsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class EnvironmentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerEnvironments")]
    public Guid Id { get; set; }

    [Column("name")]
    [Length(255)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyEnvironmentManagerEnvironments_name", ForColumns = "name")]
    public string Name { get; set; } = string.Empty;

    [Column("environmentType")]
    public int EnvironmentType { get; set; }

    [Column("endpointUrl")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? EndpointUrl { get; set; }

    [Column("isEnabled")]
    public bool IsEnabled { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? CreatedBy { get; set; }

    [Column("updatedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? UpdatedBy { get; set; }

    [Column("authenticationType")]
    public int AuthenticationType { get; set; }

    [Column("credentialReference")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? CredentialReference { get; set; }

    [Column("expectedRemoteIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? ExpectedRemoteIdentity { get; set; }

    [Column("verifiedRemoteIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerEnvironments_verifiedRemoteIdentity", ForColumns = "verifiedRemoteIdentity")]
    public string? VerifiedRemoteIdentity { get; set; }

    [Column("connectionStatus")]
    public int ConnectionStatus { get; set; }

    [Column("lastCheckedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? LastCheckedUtc { get; set; }

    [Column("lastSuccessfulConnectionUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? LastSuccessfulConnectionUtc { get; set; }

    [Column("detectedUmbracoVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? DetectedUmbracoVersion { get; set; }

    [Column("detectedPackageVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? DetectedPackageVersion { get; set; }

    [Column("detectedProtocolVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? DetectedProtocolVersion { get; set; }

    [Column("lastHealthState")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? LastHealthState { get; set; }

    [Column("lastStatusDetail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? LastStatusDetail { get; set; }

    [Column("discoveredCapabilities")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? DiscoveredCapabilities { get; set; }
}
