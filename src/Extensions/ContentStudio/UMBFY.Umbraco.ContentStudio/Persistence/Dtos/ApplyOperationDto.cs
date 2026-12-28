using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// One apply or revert attempt. Values are subject to OD-07 retention (180-day default); hashes/metadata remain.
/// Unique keys never contain NULL — use sentinels (empty string / Guid.Empty / 0).
/// </summary>
[TableName(ContentStudioPersistenceConstants.ApplyTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ApplyOperationDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioApply")]
    public Guid Id { get; set; }

    /// <summary><see cref="ApplyOperationKinds.Apply"/> or <see cref="ApplyOperationKinds.Revert"/>.</summary>
    [Column("kind")]
    [Length(16)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSApply_kind_scope", ForColumns = "kind,scopeKey,scopeRevision")]
    public string Kind { get; set; } = string.Empty;

    /// <summary>
    /// Apply: proposal id. Revert: source apply id. Never empty for a durable row.
    /// </summary>
    [Column("scopeKey")]
    public Guid ScopeKey { get; set; }

    /// <summary>Apply: proposal revision. Revert: 0 sentinel (one successful revert per apply).</summary>
    [Column("scopeRevision")]
    public int ScopeRevision { get; set; }

    [Column("proposalId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSApply_proposal", ForColumns = "proposalId")]
    public Guid ProposalId { get; set; }

    [Column("proposalRevision")]
    public int ProposalRevision { get; set; }

    [Column("contentKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSApply_content", ForColumns = "contentKey,createdUtc")]
    public Guid ContentKey { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("segment")]
    [Length(64)]
    public string Segment { get; set; } = string.Empty;

    [Column("principalKey")]
    public Guid PrincipalKey { get; set; }

    [Column("beforeContentVersionId")]
    [Length(128)]
    public string BeforeContentVersionId { get; set; } = string.Empty;

    [Column("afterContentVersionId")]
    [Length(128)]
    public string AfterContentVersionId { get; set; } = string.Empty;

    [Column("schemaFingerprint")]
    [Length(128)]
    public string SchemaFingerprint { get; set; } = string.Empty;

    [Column("mappingRevision")]
    public int MappingRevision { get; set; }

    [Column("outcome")]
    [Length(32)]
    public string Outcome { get; set; } = string.Empty;

    [Column("idempotencyKey")]
    [Length(128)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSApply_idempotency", ForColumns = "idempotencyKey")]
    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>For Apply: linked revert id if any. For Revert: source apply id. Guid.Empty sentinel when none.</summary>
    [Column("linkedOperationId")]
    public Guid LinkedOperationId { get; set; }

    [Column("valuesRetained")]
    public bool ValuesRetained { get; set; } = true;

    [Column("revertAvailableUntilUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? RevertAvailableUntilUtc { get; set; }

    [Column("bookkeepingIncomplete")]
    public bool BookkeepingIncomplete { get; set; }

    [Column("failureKind")]
    [Length(64)]
    public string FailureKind { get; set; } = string.Empty;

    [Column("failureMessageScrubbed")]
    [Length(1024)]
    public string FailureMessageScrubbed { get; set; } = string.Empty;

    [Column("correlationId")]
    public Guid CorrelationId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }
}

/// <summary>Per-property before/after values captured for an apply or revert operation.</summary>
[TableName(ContentStudioPersistenceConstants.ApplyItemTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ApplyItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioApplyItem")]
    public Guid Id { get; set; }

    [Column("applyId")]
    [ForeignKey(typeof(ApplyOperationDto), Name = "FK_umbfyCSApplyItem_apply")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSApplyItem_apply", ForColumns = "applyId")]
    public Guid ApplyId { get; set; }

    [Column("proposalItemId")]
    public Guid ProposalItemId { get; set; }

    [Column("propertyTypeKey")]
    public Guid PropertyTypeKey { get; set; }

    [Column("propertyAlias")]
    [Length(255)]
    public string PropertyAlias { get; set; } = string.Empty;

    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("role")]
    [Length(64)]
    public string Role { get; set; } = string.Empty;

    [Column("beforeValueHash")]
    [Length(128)]
    public string BeforeValueHash { get; set; } = string.Empty;

    [Column("beforeValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? BeforeValue { get; set; }

    [Column("afterValueHash")]
    [Length(128)]
    public string AfterValueHash { get; set; } = string.Empty;

    [Column("afterValue")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? AfterValue { get; set; }

    [Column("itemOutcome")]
    [Length(32)]
    public string ItemOutcome { get; set; } = string.Empty;

    [Column("sortOrder")]
    public int SortOrder { get; set; }
}

/// <summary>Operation kind constants for <see cref="ApplyOperationDto.Kind"/>.</summary>
public static class ApplyOperationKinds
{
    public const string Apply = "Apply";
    public const string Revert = "Revert";
}

/// <summary>Outcomes for apply/revert operations.</summary>
public static class ApplyOutcomes
{
    public const string InProgress = "InProgress";
    public const string Successful = "Successful";
    public const string Failed = "Failed";
    public const string BookkeepingIncomplete = "BookkeepingIncomplete";
    public const string PartialSuccess = "PartialSuccess";
    public const string Conflict = "Conflict";
    public const string Expired = "Expired";
}

/// <summary>Per-item outcomes on an apply/revert operation.</summary>
public static class ApplyItemOutcomes
{
    public const string Applied = "Applied";
    public const string Reverted = "Reverted";
    public const string RevertConflict = "RevertConflict";
    public const string Skipped = "Skipped";
}
