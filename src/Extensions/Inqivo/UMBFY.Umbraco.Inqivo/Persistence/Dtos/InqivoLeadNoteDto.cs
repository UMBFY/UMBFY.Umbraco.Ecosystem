using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

[TableName(InqivoPersistenceConstants.LeadNoteTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadNoteDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLeadNote")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadNote_site", ForColumns = "siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("leadId")]
    [ForeignKey(typeof(InqivoLeadDto), Name = "FK_umbfyInqivoLeadNote_lead")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadNote_lead_created", ForColumns = "leadId,createdUtc,id")]
    public Guid LeadId { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("body")]
    [Length(2000)]
    public string Body { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }
}
