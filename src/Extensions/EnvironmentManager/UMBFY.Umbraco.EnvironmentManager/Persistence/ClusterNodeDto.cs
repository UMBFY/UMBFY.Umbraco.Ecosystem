using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.ClusterNodesTableName)]
[PrimaryKey("nodeIdentity", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ClusterNodeDto
{
    [Column("nodeIdentity")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerClusterNodes")]
    [Length(128)]
    public string NodeIdentity { get; set; } = string.Empty;

    [Column("machineIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? MachineIdentity { get; set; }

    [Column("instanceIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? InstanceIdentity { get; set; }

    [Column("role")]
    public int Role { get; set; }

    [Column("applicationVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? ApplicationVersion { get; set; }

    [Column("umbracoVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? UmbracoVersion { get; set; }

    [Column("packageVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? PackageVersion { get; set; }

    [Column("lastHeartbeatUtc")]
    public DateTime LastHeartbeatUtc { get; set; }

    [Column("healthStatus")]
    public int HealthStatus { get; set; }

    [Column("cacheStatus")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? CacheStatus { get; set; }

    [Column("hostingProvider")]
    public int HostingProvider { get; set; }

    [Column("observationKind")]
    public int ObservationKind { get; set; }

    [Column("endpointUrl")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? EndpointUrl { get; set; }
}
