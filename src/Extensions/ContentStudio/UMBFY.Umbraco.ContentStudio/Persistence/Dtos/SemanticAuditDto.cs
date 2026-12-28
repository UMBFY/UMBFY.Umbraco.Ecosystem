using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.AuditTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SemanticAuditDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioSemanticAudit")]
    public Guid Id { get; set; }

    [Column("occurredUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSSemanticAudit_occurred", ForColumns = "occurredUtc")]
    public DateTime OccurredUtc { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("action")]
    [Length(64)]
    public string Action { get; set; } = string.Empty;

    [Column("entityKind")]
    [Length(32)]
    public string EntityKind { get; set; } = string.Empty;

    [Column("entityId")]
    public Guid EntityId { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("contentTypeAlias")]
    [Length(255)]
    public string ContentTypeAlias { get; set; } = string.Empty;

    [Column("role")]
    [Length(64)]
    public string Role { get; set; } = string.Empty;

    [Column("beforePropertyAlias")]
    [Length(255)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? BeforePropertyAlias { get; set; }

    [Column("afterPropertyAlias")]
    [Length(255)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? AfterPropertyAlias { get; set; }

    [Column("detail")]
    [Length(1024)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Detail { get; set; }
}
