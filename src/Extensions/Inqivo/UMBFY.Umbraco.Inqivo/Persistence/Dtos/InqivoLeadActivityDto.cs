using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Append-only metadata for lead creation and status transitions; never stores contact or submission data.</summary>
[TableName(InqivoPersistenceConstants.LeadActivityTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadActivityDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLeadActivity")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadActivity_site_lead_revision", ForColumns = "siteRootKey,leadId,revision")]
    public Guid SiteRootKey { get; set; }

    [Column("leadId")]
    [ForeignKey(typeof(InqivoLeadDto), Name = "FK_umbfyInqivoLeadActivity_lead")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoLeadActivity_lead_revision", ForColumns = "leadId,revision")]
    public Guid LeadId { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("kind")]
    public int Kind { get; set; }

    [Column("revision")]
    public int Revision { get; set; }

    [Column("previousStatus")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? PreviousStatus { get; set; }

    [Column("currentStatus")]
    public int CurrentStatus { get; set; }

    [Column("occurredUtc")]
    public DateTime OccurredUtc { get; set; }
}
