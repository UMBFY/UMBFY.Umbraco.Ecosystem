using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BizDiscoveryApplyTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessDiscoveryApplyDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyCSBizDiscoveryApply")]
    public Guid Id { get; set; }

    [Column("proposalId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSBizDiscoveryApply_proposal", ForColumns = "proposalId")]
    public Guid ProposalId { get; set; }

    [Column("proposalRevision")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSBizDiscoveryApply_proposalRev", ForColumns = "proposalId,proposalRevision")]
    public int ProposalRevision { get; set; }

    [Column("profileId")]
    public Guid ProfileId { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("principalKey")]
    public Guid PrincipalKey { get; set; }

    [Column("leaseOwner")]
    public Guid LeaseOwner { get; set; }

    [Column("leaseExpiresUtc")]
    public DateTime LeaseExpiresUtc { get; set; }

    [Column("state")]
    [Length(32)]
    public string State { get; set; } = string.Empty;

    [Column("businessOutcome")]
    [Length(32)]
    public string BusinessOutcome { get; set; } = "NotAttempted";

    [Column("brandOutcome")]
    [Length(32)]
    public string BrandOutcome { get; set; } = "NotAttempted";

    [Column("cultureOverrideOutcome")]
    [Length(32)]
    public string CultureOverrideOutcome { get; set; } = "NotAttempted";

    [Column("expectedProfileRevision")]
    public int ExpectedProfileRevision { get; set; }

    [Column("expectedOverrideRevision")]
    public int ExpectedOverrideRevision { get; set; }

    [Column("resultProfileRevision")]
    public int ResultProfileRevision { get; set; }

    [Column("resultOverrideRevision")]
    public int ResultOverrideRevision { get; set; }

    [Column("idempotencyKey")]
    [Length(128)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSBizDiscoveryApply_idempotency", ForColumns = "idempotencyKey")]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("detail")]
    [Length(1024)]
    public string Detail { get; set; } = string.Empty;
}