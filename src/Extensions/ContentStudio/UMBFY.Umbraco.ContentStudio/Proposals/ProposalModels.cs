namespace UMBFY.Umbraco.ContentStudio.Proposals;

/// <summary>Masked proposal view for the Management API. Values are validated package-owned text only.</summary>
public sealed class ProposalView
{
    public required Guid Id { get; init; }
    public required Guid JobId { get; init; }
    public required string State { get; init; }
    public required int Revision { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required Guid ContentKey { get; init; }
    public required string Culture { get; init; }
    public required string ContentVersionId { get; init; }
    public required string SchemaFingerprint { get; init; }
    public required int MappingRevision { get; init; }
    public required string PromptTemplateVersion { get; init; }
    /// <summary>Set when the proposal has its own review screen: page-plan, page-content, translation or picture.</summary>
    public string? ReviewKind { get; init; }
    public required string ProviderId { get; init; }
    public required string ModelId { get; init; }
    public required Guid CorrelationId { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime ExpiresUtc { get; init; }
    /// <summary>Principal that requested the generation job (four-eyes checks).</summary>
    public required Guid RequestedByPrincipalKey { get; init; }
    public string? StaleReason { get; init; }
    /// <summary>Rule-level health notes only (OD-11 Proposed — never numeric score deltas).</summary>
    public required IReadOnlyList<ProposalHealthImpactNote> HealthImpactNotes { get; init; }
    public required IReadOnlyList<ProposalItemView> Items { get; init; }
}

public sealed class ProposalItemView
{
    public required Guid Id { get; init; }
    public required string Role { get; init; }
    public required Guid PropertyTypeKey { get; init; }
    public required string PropertyAlias { get; init; }
    public required string Culture { get; init; }
    public required string EditorKind { get; init; }
    public required string BindingFingerprint { get; init; }
    public required string BeforeValueHash { get; init; }
    public string? BeforeValue { get; init; }
    public string? ProposedValue { get; init; }
    public required string ItemState { get; init; }
    public string? UnsupportedReason { get; init; }
    public string? Rationale { get; init; }
    public required int SortOrder { get; init; }
    /// <summary>Recorded decision verb when decided (<c>Accepted</c>/<c>Rejected</c>); empty when pending.</summary>
    public string? Decision { get; init; }
    public Guid? DecidedBy { get; init; }
    public DateTime? DecidedUtc { get; init; }
    public bool CanAccept { get; init; }
    public bool CanReject { get; init; }
    public bool CanClear { get; init; }
}

public sealed class ProposalListView
{
    public required IReadOnlyList<ProposalSummaryView> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public sealed class ProposalSummaryView
{
    public required Guid Id { get; init; }
    public required Guid JobId { get; init; }
    public required string State { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required Guid ContentKey { get; init; }
    public required string Culture { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime ExpiresUtc { get; init; }
    /// <summary>Same as <see cref="ProposalView.ReviewKind"/>.</summary>
    public string? ReviewKind { get; init; }
    public required int ItemCount { get; init; }
    public required int PendingCount { get; init; }
    public required int AcceptedCount { get; init; }
    public required int RejectedCount { get; init; }
}

/// <summary>Rule-level impact only. Never a numeric score delta while OD-11 remains Proposed.</summary>
public sealed class ProposalHealthImpactNote
{
    public required string Role { get; init; }
    public required string PropertyAlias { get; init; }
    public required string Note { get; init; }
}

public sealed class ProposalDecisionRequest
{
    /// <summary>Optimistic concurrency token from <see cref="ProposalView.Revision"/>.</summary>
    public int ExpectedRevision { get; set; }

    public Guid? ItemId { get; set; }
}

public sealed class ProposalDecisionResult
{
    public required ProposalView Proposal { get; init; }
    public required bool Conflict { get; init; }
    public string? Message { get; init; }
}

public class ProposalServiceException : Exception
{
    public ProposalServiceException(string message) : base(message)
    {
    }
}

public sealed class ProposalNotFoundException : ProposalServiceException
{
    public ProposalNotFoundException()
        : base("Proposal was not found.")
    {
    }
}

public sealed class ProposalConcurrencyException : ProposalServiceException
{
    public ProposalConcurrencyException(string message)
        : base(message)
    {
    }
}

public sealed class ProposalReadForbiddenException : ProposalServiceException
{
    public ProposalReadForbiddenException(string message)
        : base(message)
    {
    }
}

public sealed class ProposalDecisionForbiddenException : ProposalServiceException
{
    public ProposalDecisionForbiddenException(string message)
        : base(message)
    {
    }
}

public sealed class ProposalStaleException : ProposalServiceException
{
    public ProposalStaleException(string message)
        : base(message)
    {
    }
}

public sealed class ProposalValidationException : ProposalServiceException
{
    public ProposalValidationException(string message)
        : base(message)
    {
    }
}
