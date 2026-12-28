using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>Connection, credential and consent audit metadata. No secrets, no authored content.</summary>
[TableName(ContentStudioPersistenceConstants.AiConnectionAuditTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class AiConnectionAuditDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioAiConnectionAudit")]
    public Guid Id { get; set; }

    [Column("occurredUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSAiConnectionAudit_occurred", ForColumns = "occurredUtc")]
    public DateTime OccurredUtc { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("action")]
    [Length(64)]
    public string Action { get; set; } = string.Empty;

    /// <summary>No foreign key: audit outlives a deleted connection until retention purges it.</summary>
    [Column("connectionId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSAiConnectionAudit_connection", ForColumns = "connectionId")]
    public Guid ConnectionId { get; set; }

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("detail")]
    [Length(1024)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Detail { get; set; }
}
