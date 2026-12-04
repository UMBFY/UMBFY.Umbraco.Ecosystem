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
    public required string ProviderId { get; init; }
    public required string ModelId { get; init; }
    public required Guid CorrelationId { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public required DateTime ExpiresUtc { get; init; }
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
    public required int ItemCount { get; init; }
}
