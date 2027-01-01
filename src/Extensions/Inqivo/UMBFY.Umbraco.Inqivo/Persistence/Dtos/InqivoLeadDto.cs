using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Site-scoped opportunity; the contact is optional and not its identity.</summary>
[TableName(InqivoPersistenceConstants.LeadTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadDto
{
    // Populated by authorized detail reads; not a persisted column.
    internal bool SourceOwned { get; set; }

    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLead")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLead_site_status_updated", ForColumns = "siteRootKey,status,updatedUtc,id")]
    public Guid SiteRootKey { get; set; }

    [Column("contactId")]
    [ForeignKey(typeof(InqivoContactDto), Name = "FK_umbfyInqivoLead_contact")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLead_contact", ForColumns = "contactId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ContactId { get; set; }

    [Column("displayName")]
    [Length(200)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("status")]
    public int Status { get; set; }

    [Column("revision")]
    public int Revision { get; set; } = 1;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
