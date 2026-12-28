using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Durable generation job row. Holds execution, recovery and audit metadata only — never credentials, prompts or
/// raw provider responses.
/// </summary>
[TableName(ContentStudioPersistenceConstants.JobTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class GenerationJobDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioJob")]
    public Guid Id { get; set; }

    [Column("state")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSJob_state_lease", ForColumns = "state,leaseExpiresUtc")]
    public string State { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSJob_site_content", ForColumns = "siteRootKey,contentKey,createdUtc")]
    public Guid SiteRootKey { get; set; }

    [Column("contentKey")]
    public Guid ContentKey { get; set; }

    /// <summary>Empty string = invariant / unspecified culture (sentinel; never NULL).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    /// <summary>Empty string = no segment (sentinel; never NULL).</summary>
    [Column("segment")]
    [Length(64)]
    public string Segment { get; set; } = string.Empty;

    [Column("scopeKind")]
    [Length(32)]
    public string ScopeKind { get; set; } = string.Empty;

    [Column("jobType")]
    [Length(64)]
    public string JobType { get; set; } = string.Empty;

    /// <summary>JSON array of requested semantic role aliases. Not a prompt.</summary>
    [Column("requestedRolesJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string RequestedRolesJson { get; set; } = "[]";

    /// <summary>
    /// Optional editorial brief (customer content). Retained with the job row and purged with terminal-job retention.
    /// Never logged or copied into audit detail. Empty string when absent (sentinel; never NULL).
    /// </summary>
    [Column("briefText")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string BriefText { get; set; } = string.Empty;

    /// <summary>
    /// Bounded structured request metadata (profile, sources, scopes, fingerprints). Never prompts or provider output.
    /// Empty string when absent (sentinel; never NULL).
    /// </summary>
    [Column("jobContextJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string JobContextJson { get; set; } = string.Empty;

    [Column("requestedByPrincipalKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSJob_principal", ForColumns = "requestedByPrincipalKey,createdUtc")]
    public Guid RequestedByPrincipalKey { get; set; }

    [Column("permissionSnapshotHash")]
    [Length(128)]
    public string PermissionSnapshotHash { get; set; } = string.Empty;

    [Column("providerConnectionId")]
    public Guid ProviderConnectionId { get; set; }

    [Column("providerId")]
    [Length(128)]
    public string ProviderId { get; set; } = string.Empty;

    [Column("modelId")]
    [Length(255)]
    public string ModelId { get; set; } = string.Empty;

    [Column("promptTemplateVersion")]
    [Length(64)]
    public string PromptTemplateVersion { get; set; } = string.Empty;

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

    [Column("idempotencyKey")]
    [Length(128)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSJob_idempotency", ForColumns = "idempotencyKey")]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Column("attemptCount")]
    public int AttemptCount { get; set; }

    [Column("maxAttempts")]
    public int MaxAttempts { get; set; }

    [Column("deadlineUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? DeadlineUtc { get; set; }

    /// <summary>Empty string when no worker holds the lease (sentinel; never NULL).</summary>
    [Column("leaseOwner")]
    [Length(128)]
    public string LeaseOwner { get; set; } = string.Empty;

    /// <summary>
    /// Lease expiry. When not leased, uses <see cref="ContentStudioPersistenceConstants.NoLeaseExpiresUtc"/> so the
    /// column is never NULL (portable unique/index behaviour).
    /// </summary>
    [Column("leaseExpiresUtc")]
    public DateTime LeaseExpiresUtc { get; set; }

    [Column("heartbeatUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? HeartbeatUtc { get; set; }

    [Column("cancelRequestedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CancelRequestedUtc { get; set; }

    /// <summary><see cref="Guid.Empty"/> when no cancel has been requested.</summary>
    [Column("cancelRequestedBy")]
    public Guid CancelRequestedBy { get; set; }

    [Column("failureKind")]
    [Length(64)]
    public string FailureKind { get; set; } = string.Empty;

    [Column("failureMessageScrubbed")]
    [Length(1024)]
    public string FailureMessageScrubbed { get; set; } = string.Empty;

    [Column("estimatedTokens")]
    public int EstimatedTokens { get; set; }

    [Column("actualTokens")]
    public int ActualTokens { get; set; }

    [Column("usageEstimated")]
    public bool UsageEstimated { get; set; }

    [Column("correlationId")]
    public Guid CorrelationId { get; set; }

    /// <summary>
    /// Validated proposal id when the job completed successfully. <see cref="Guid.Empty"/> until a proposal exists
    /// (sentinel; never NULL). A job must not be <c>Completed</c> while this remains empty.
    /// </summary>
    [Column("proposalId")]
    public Guid ProposalId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("startedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? StartedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("expiresUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSJob_expires", ForColumns = "expiresUtc")]
    public DateTime ExpiresUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    /// <summary>See <see cref="Jobs.GenerationJobPriorities"/>. The default matches jobs made before the column existed.</summary>
    [Column("priority")]
    [Constraint(Default = "10")]
    public int Priority { get; set; } = Jobs.GenerationJobPriorities.Interactive;

    /// <summary>The models that may continue when a limit is reached. See <see cref="Jobs.GenerationJobRoute"/>.</summary>
    [Column("aiRouteJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? AiRouteJson { get; set; }
}
