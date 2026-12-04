using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.MappingTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SemanticMappingDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioSemanticMapping")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSSemanticMapping_scope", ForColumns = "siteRootKey,scopeKind,contentTypeKey,culture,role")]
    public Guid SiteRootKey { get; set; }

    [Column("scopeKind")]
    [Length(32)]
    public string ScopeKind { get; set; } = string.Empty;

    [Column("contentTypeKey")]
    public Guid ContentTypeKey { get; set; }

    [Column("contentTypeAlias")]
    [Length(255)]
    public string ContentTypeAlias { get; set; } = string.Empty;

    /// <summary>Empty string = all cultures (sentinel; never NULL).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    [Column("role")]
    [Length(64)]
    public string Role { get; set; } = string.Empty;

    [Column("disposition")]
    [Length(32)]
    public string Disposition { get; set; } = string.Empty;

    [Column("propertyTypeKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? PropertyTypeKey { get; set; }

    [Column("propertyAlias")]
    [Length(255)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? PropertyAlias { get; set; }

    [Column("source")]
    [Length(32)]
    public string Source { get; set; } = string.Empty;

    [Column("bindingFingerprint")]
    [Length(128)]
    public string BindingFingerprint { get; set; } = string.Empty;

    [Column("status")]
    [Length(32)]
    public string Status { get; set; } = string.Empty;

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
