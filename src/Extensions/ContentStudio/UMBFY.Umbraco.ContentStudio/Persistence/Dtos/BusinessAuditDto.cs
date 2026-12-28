using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BusinessAuditTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessAuditDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioBusinessAudit")]
    public Guid Id { get; set; }

    [Column("occurredUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSBusinessAudit_occurred", ForColumns = "occurredUtc")]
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

    [Column("profileId")]
    public Guid ProfileId { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("detail")]
    [Length(1024)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Detail { get; set; }
}
