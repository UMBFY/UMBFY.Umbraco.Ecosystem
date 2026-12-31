using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

[TableName(InqivoPersistenceConstants.LeadErasureTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadErasureDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLeadErasure")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadErasure_site", ForColumns = "siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("actorKey")]
    public Guid ActorKey { get; set; }

    [Column("kind")]
    public int Kind { get; set; }

    [Column("occurredUtc")]
    public DateTime OccurredUtc { get; set; }
}
