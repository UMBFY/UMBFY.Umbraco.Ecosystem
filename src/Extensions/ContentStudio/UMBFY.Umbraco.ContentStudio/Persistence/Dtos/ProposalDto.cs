using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Reviewable generation result. Created only after whole-output validation. Never stores credentials, prompts or raw
/// provider responses — only validated proposed values and snapshot metadata.
/// </summary>
[TableName(ContentStudioPersistenceConstants.ProposalTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ProposalDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioProposal")]
    public Guid Id { get; set; }

    [Column("jobId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSProposal_job", ForColumns = "jobId")]
    public Guid JobId { get; set; }

    [Column("state")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSProposal_state", ForColumns = "state,createdUtc")]
    public string State { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSProposal_site_content", ForColumns = "siteRootKey,contentKey,createdUtc")]
    public Guid SiteRootKey { get; set; }

    [Column("contentKey")]
    public Guid ContentKey { get; set; }

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("segment")]
    [Length(64)]
    public string Segment { get; set; } = string.Empty;

    [Column("contentVersionId")]
    [Length(128)]
    public string ContentVersionId { get; set; } = string.Empty;

    [Column("contentUpdateUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ContentUpdateUtc { get; set; }

    [Column("schemaFingerprint")]
    [Length(128)]
    public string SchemaFingerprint { get; set; } = string.Empty;

    [Column("mappingRevision")]
    public int MappingRevision { get; set; }

    [Column("promptTemplateVersion")]
    [Length(64)]
    public string PromptTemplateVersion { get; set; } = string.Empty;

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    /// <summary><see cref="Guid.Empty"/> when this proposal does not supersede another.</summary>
    [Column("supersedesProposalId")]
    public Guid SupersedesProposalId { get; set; }

    [Column("correlationId")]
    public Guid CorrelationId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSProposal_expires", ForColumns = "expiresUtc")]
    public DateTime ExpiresUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
