using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.GuidanceTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SemanticGuidanceDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioSemanticGuidance")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSSemanticGuidance_scope", ForColumns = "siteRootKey,scopeKind,contentTypeKey,culture,role")]
    public Guid SiteRootKey { get; set; }

    [Column("scopeKind")]
    [Length(32)]
    public string ScopeKind { get; set; } = string.Empty;

    [Column("contentTypeKey")]
    public Guid ContentTypeKey { get; set; }

    [Column("contentTypeAlias")]
    [Length(255)]
    public string ContentTypeAlias { get; set; } = string.Empty;

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    /// <summary>Empty = type-level purpose guidance; otherwise a property role id.</summary>
    [Column("role")]
    [Length(64)]
    public string Role { get; set; } = string.Empty;

    [Column("guidanceText")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string GuidanceText { get; set; } = string.Empty;

    [Column("maxLength")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? MaxLength { get; set; }

    [Column("revision")]
    public int Revision { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}
