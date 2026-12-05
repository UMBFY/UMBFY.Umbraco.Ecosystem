using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// One extracted knowledge fragment from a website content property (or nested block element).
/// Stores plain text only — never raw HTML. Never log <see cref="ExtractedText"/>.
/// </summary>
[TableName(ContentStudioPersistenceConstants.KnowledgeItemTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class KnowledgeItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioKnowledgeItem")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSKnowledgeItem_profile", ForColumns = "profileId")]
    public Guid ProfileId { get; set; }

    [Column("sourceId")]
    [ForeignKey(typeof(KnowledgeSourceDto), Name = "FK_umbfyCSKnowledgeItem_source")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSKnowledgeItem_scope", ForColumns = "sourceId,contentKey,propertyAlias,blockElementKey,culture")]
    public Guid SourceId { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("contentKey")]
    public Guid ContentKey { get; set; }

    [Column("contentTypeKey")]
    public Guid ContentTypeKey { get; set; }

    [Column("propertyAlias")]
    [Length(255)]
    public string PropertyAlias { get; set; } = string.Empty;

    /// <summary>
    /// Block element key when the text came from a nested Block Grid / Block List item.
    /// <see cref="Guid.Empty"/> for top-level properties (sentinel; never NULL).
    /// </summary>
    [Column("blockElementKey")]
    public Guid BlockElementKey { get; set; }

    /// <summary>Empty string = invariant / all-cultures sentinel (never NULL).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    /// <summary>Mapped semantic role alias, or empty when unclassified.</summary>
    [Column("semanticRole")]
    [Length(64)]
    public string SemanticRole { get; set; } = string.Empty;

    /// <summary>Plain text extracted from the property. Never log this value.</summary>
    [Column("extractedText")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ExtractedText { get; set; } = string.Empty;

    [Column("sourceRevision")]
    [Length(128)]
    public string SourceRevision { get; set; } = string.Empty;

    [Column("extractedUtc")]
    public DateTime ExtractedUtc { get; set; }

    [Column("contentFingerprint")]
    [Length(128)]
    public string ContentFingerprint { get; set; } = string.Empty;

    [Column("extractionStatus")]
    [Length(32)]
    public string ExtractionStatus { get; set; } = string.Empty;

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
