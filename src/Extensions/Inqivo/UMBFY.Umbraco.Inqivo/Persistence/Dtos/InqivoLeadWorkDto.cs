using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

[TableName(InqivoPersistenceConstants.LeadWorkTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadWorkDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLeadWork")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadWork_site", ForColumns = "siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("leadId")]
    [ForeignKey(typeof(InqivoLeadDto), Name = "FK_umbfyInqivoLeadWork_lead")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoLeadWork_lead", ForColumns = "leadId")]
    public Guid LeadId { get; set; }

    [Column("assignedUserKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? AssignedUserKey { get; set; }

    [Column("followUpDueUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? FollowUpDueUtc { get; set; }
}
