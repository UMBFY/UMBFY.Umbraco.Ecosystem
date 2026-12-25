using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Lease-based knowledge extraction job (M3.9.3). Separate from AI generation jobs — never coupled.
/// Holds progress / failure metadata only; never stores extracted text.
/// </summary>
[TableName(ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class KnowledgeExtractionJobDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioKnowledgeExtractionJob")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSKnowledgeExtractionJob_profile", ForColumns = "profileId,createdUtc")]
    public Guid ProfileId { get; set; }

    [Column("state")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSKnowledgeExtractionJob_state_lease", ForColumns = "state,leaseExpiresUtc")]
    public string State { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    /// <summary>Empty string = invariant / all-cultures sentinel (never NULL).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    /// <summary>
    /// JSON scope: selected content keys, includeDescendants, limits. Never extracted text.
    /// </summary>
    [Column("scopeJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ScopeJson { get; set; } = "{}";

    [Column("requestedBy")]
    public Guid RequestedBy { get; set; }

    /// <summary>JSON progress counters (discovered / extracted / skipped / failed). Never extracted text.</summary>
    [Column("progressJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ProgressJson { get; set; } = "{}";

    [Column("failureMessage")]
    [Length(1024)]
    public string FailureMessage { get; set; } = string.Empty;

    /// <summary>Empty string when no worker holds the lease (sentinel; never NULL).</summary>
    [Column("leaseOwner")]
    [Length(128)]
    public string LeaseOwner { get; set; } = string.Empty;

    /// <summary>
    /// Lease expiry. When not leased, uses <see cref="ContentStudioPersistenceConstants.NoLeaseExpiresUtc"/>.
    /// </summary>
    [Column("leaseExpiresUtc")]
    public DateTime LeaseExpiresUtc { get; set; }

    [Column("heartbeatUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? HeartbeatUtc { get; set; }

    [Column("cancelRequestedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CancelRequestedUtc { get; set; }

    [Column("attemptCount")]
    public int AttemptCount { get; set; }

    [Column("maxAttempts")]
    public int MaxAttempts { get; set; }

    /// <summary>Optional idempotency key; empty string when unused (sentinel; never NULL).</summary>
    [Column("idempotencyKey")]
    [Length(128)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSKnowledgeExtractionJob_idempotency", ForColumns = "idempotencyKey")]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSKnowledgeExtractionJob_expires", ForColumns = "expiresUtc")]
    public DateTime ExpiresUtc { get; set; }
}
