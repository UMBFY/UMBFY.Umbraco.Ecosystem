using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Site-scoped identity. Workflow-owned records are tracked separately; no automatic matching.</summary>
[TableName(InqivoPersistenceConstants.ContactTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoContactDto
{
    // Populated by authorized detail reads; not a persisted column.
    internal bool SourceOwned { get; set; }

    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoContact")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoContact_site_updated", ForColumns = "siteRootKey,updatedUtc,id")]
    public Guid SiteRootKey { get; set; }

    [Column("displayName")]
    [Length(200)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("email")]
    [Length(254)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Email { get; set; }

    [Column("phone")]
    [Length(50)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Phone { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
