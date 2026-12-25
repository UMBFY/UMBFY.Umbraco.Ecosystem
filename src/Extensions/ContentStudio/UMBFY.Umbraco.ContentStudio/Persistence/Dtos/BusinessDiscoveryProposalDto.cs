using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// AI-assisted business discovery result separate from content-generation proposals. Stores validated suggestions only.
/// </summary>
[TableName(ContentStudioPersistenceConstants.BizDiscoveryProposalTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessDiscoveryProposalDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCSDiscoveryProposal")]
    public Guid Id { get; set; }

    [Column("jobId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSDiscoveryProposal_job", ForColumns = "jobId")]
    public Guid JobId { get; set; }

    [Column("profileId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSDiscoveryProposal_profile", ForColumns = "profileId,createdUtc")]
    public Guid ProfileId { get; set; }

    [Column("state")]
    [Length(32)]
    public string State { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    [Column("scopesJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ScopesJson { get; set; } = "[]";

    [Column("promptTemplateVersion")]
    [Length(64)]
    public string PromptTemplateVersion { get; set; } = string.Empty;

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    [Column("correlationId")]
    public Guid CorrelationId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSDiscoveryProposal_expires", ForColumns = "expiresUtc")]
    public DateTime ExpiresUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}