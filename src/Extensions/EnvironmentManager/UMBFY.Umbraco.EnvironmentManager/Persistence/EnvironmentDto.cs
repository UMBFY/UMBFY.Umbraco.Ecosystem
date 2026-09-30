using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>
/// Package-owned environment metadata. Intentionally omits credentials, API keys,
/// tokens, and connection material.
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
}
