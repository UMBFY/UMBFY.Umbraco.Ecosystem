using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.PromotionRoutesTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class PromotionRouteDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerPromotionRoutes")]
    public Guid Id { get; set; }

    [Column("sourceEnvironmentId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyEnvironmentManagerPromotionRoutes_pair", ForColumns = "sourceEnvironmentId,targetEnvironmentId")]
    public Guid SourceEnvironmentId { get; set; }

    [Column("targetEnvironmentId")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("isEnabled")]
    public bool IsEnabled { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? CreatedBy { get; set; }
}

[TableName(EnvironmentManagerConstants.CredentialAuditsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class CredentialAuditDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerCredentialAudits")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerCredentialAudits_env", ForColumns = "environmentId,occurredUtc")]
    public Guid EnvironmentId { get; set; }

    [Column("eventKind")]
    public int EventKind { get; set; }

    [Column("actor")]
    [Length(255)]
    public string Actor { get; set; } = string.Empty;

    [Column("occurredUtc")]
    public DateTime OccurredUtc { get; set; }

    /// <summary>Non-secret detail only. Never store API keys or protected payloads here.</summary>
    [Column("detail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? Detail { get; set; }
}

[TableName(EnvironmentManagerConstants.SetupStateTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SetupStateDto
{
    /// <summary>Singleton row id — always <see cref="SingletonId"/>.</summary>
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerSetupState")]
    public Guid Id { get; set; }

    [Column("completedStepsJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string CompletedStepsJson { get; set; } = "[]";

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    public static readonly Guid SingletonId = Guid.Parse("00000000-0000-4000-8000-000000000012");
}
