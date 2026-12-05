namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public class BusinessDiscoveryPreflightRequest
{
    public Guid ProfileId { get; set; }
    public Guid SiteRootKey { get; set; }
    public string? Culture { get; set; }
    public List<Guid>? SourceIds { get; set; }
    public List<Guid>? ManualSourceIds { get; set; }
    public List<string>? Scopes { get; set; }
    public Guid ProviderConnectionId { get; set; }
    public bool IncludeCurrentDocuments { get; set; }
}

public sealed class BusinessDiscoveryExcludedSource
{
    public required Guid Id { get; init; }
    public required string Reason { get; init; }
}

public sealed class BusinessDiscoveryPreflightResult
{
    public required bool CanStart { get; init; }
    public required IReadOnlyList<string> Blockers { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required int SelectedSourceCount { get; init; }
    public required int EstimatedContextChars { get; init; }
    public required int EstimatedTokens { get; init; }
    public required IReadOnlyList<string> IncludedCategories { get; init; }
    public required IReadOnlyList<BusinessDiscoveryExcludedSource> ExcludedSources { get; init; }
    public string? DestinationHost { get; init; }
    public required bool RequiresConsent { get; init; }
    public string? ConsentPolicyVersion { get; init; }
    public required IReadOnlyList<string> ConsentCategoriesRequired { get; init; }
    public required string ApplyTarget { get; init; }
    public string? ApplyTargetCulture { get; init; }
}

public sealed class BusinessDiscoveryStartRequest : BusinessDiscoveryPreflightRequest
{
    public string? IdempotencyKey { get; set; }
    public int ExpectedProfileRevision { get; set; }
    public bool ConsentAcknowledged { get; set; }
}

public sealed class BusinessDiscoverySuggestionView
{
    public required Guid Id { get; init; }
    public required string FieldPath { get; init; }
    public required string DocumentKind { get; init; }
    public required string OperationType { get; init; }
    public string? CurrentValue { get; init; }
    public string? ProposedValue { get; init; }
    public required IReadOnlyList<Guid> SourceIds { get; init; }
    public required IReadOnlyList<Guid> ItemIds { get; init; }
    public required string EvidenceClass { get; init; }
    public required string Reason { get; init; }
    public required string ValidationStatus { get; init; }
    public required string ReviewStatus { get; init; }
    public required int Revision { get; init; }
}

public sealed class BusinessDiscoveryProposalSummaryView
{
    public required Guid Id { get; init; }
    public required Guid JobId { get; init; }
    public required string State { get; init; }
    public required int Revision { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime ExpiresUtc { get; init; }
    public required int ItemCount { get; init; }
}

public sealed class BusinessDiscoveryProposalView
{
    public required Guid Id { get; init; }
    public required Guid JobId { get; init; }
    public required Guid ProfileId { get; init; }
    public required string State { get; init; }
    public required int Revision { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required string ApplyTarget { get; init; }
    public string? ApplyTargetCulture { get; init; }
    public required IReadOnlyList<string> Scopes { get; init; }
    public required IReadOnlyList<BusinessDiscoverySuggestionView> Suggestions { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime ExpiresUtc { get; init; }
    public required bool CanDecide { get; init; }
}

public sealed class BusinessDiscoveryProposalListView
{
    public required IReadOnlyList<BusinessDiscoveryProposalSummaryView> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public sealed class BusinessDiscoveryItemDecision
{
    public Guid ItemId { get; set; }
    public string? Decision { get; set; }
    public string? EditedValue { get; set; }
}

public sealed class BusinessDiscoveryDecisionRequest
{
    public int ExpectedRevision { get; set; }
    public List<BusinessDiscoveryItemDecision>? Decisions { get; set; }
}

public sealed class BusinessDiscoveryApplyRequest
{
    public int ExpectedRevision { get; set; }
    public int ExpectedProfileRevision { get; set; }
    public int? ExpectedCultureOverrideRevision { get; set; }
    public string? IdempotencyKey { get; set; }
}

public class BusinessDiscoveryException : Exception
{
    protected BusinessDiscoveryException(string message) : base(message)
    {
    }
}

public sealed class BusinessDiscoveryValidationException : BusinessDiscoveryException
{
    public BusinessDiscoveryValidationException(string message) : base(message)
    {
    }
}

public sealed class BusinessDiscoveryForbiddenException : BusinessDiscoveryException
{
    public BusinessDiscoveryForbiddenException(string message) : base(message)
    {
    }
}

public sealed class BusinessDiscoveryNotFoundException : BusinessDiscoveryException
{
    public BusinessDiscoveryNotFoundException() : base("Resource not found.")
    {
    }
}

public sealed class BusinessDiscoveryConcurrencyException : BusinessDiscoveryException
{
    public BusinessDiscoveryConcurrencyException(string message) : base(message)
    {
    }
}

public sealed class BusinessDiscoveryStaleException : BusinessDiscoveryException
{
    public BusinessDiscoveryStaleException(string message) : base(message)
    {
    }
}