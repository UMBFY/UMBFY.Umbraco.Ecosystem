using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Semantics;

public interface ISemanticMappingService
{
    Task<SemanticEffectiveMappingsResponse> GetEffectiveAsync(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
        Guid contentTypeKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Content Mapping suggestions for a document type. When <paramref name="siteRootKey"/> is provided,
    /// roles that already have an explicit or None decision in that scope are marked <c>AlreadyDecided</c>
    /// and excluded from default bulk-approval eligibility.
    /// </summary>
    Task<IReadOnlyList<SemanticSuggestionView>> GetSuggestionsAsync(
        Guid contentTypeKey,
        Guid siteRootKey,
        string? culture,
        bool includeAlreadyDecided = false,
        CancellationToken cancellationToken = default);

    Task<SemanticMappingView> CreateAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<SemanticMappingView> UpdateAsync(
        Guid id,
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default);

    Task<SemanticMappingView> PromoteSuggestionAsync(
        SemanticMappingWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Promotes multiple suggestions. Existing approved / None decisions are skipped (never overwritten).
    /// </summary>
    Task<SemanticBulkPromoteResult> PromoteSuggestionsBulkAsync(
        SemanticBulkPromoteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<SemanticMappingView> ReconfirmAsync(
        Guid id,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SemanticGuidanceView>> ListGuidanceAsync(
        Guid? siteRootKey,
        Guid? contentTypeKey,
        CancellationToken cancellationToken = default);

    Task<SemanticGuidanceView> CreateGuidanceAsync(
        SemanticGuidanceWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task<SemanticGuidanceView> UpdateGuidanceAsync(
        Guid id,
        SemanticGuidanceWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    Task DeleteGuidanceAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default);

    Task<SemanticMappingExportDocument> ExportAsync(
        Guid? siteRootKey,
        CancellationToken cancellationToken = default);

    Task<SemanticImportPreviewResult> PreviewImportAsync(
        SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes every row accepted by validation in one transaction (all or nothing). Rows rejected by validation are
    /// reported in <see cref="SemanticImportApplyResult.Issues"/> exactly as preview reports them.
    /// </summary>
    Task<SemanticImportApplyResult> ApplyImportAsync(
        SemanticMappingExportDocument document,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    /// <summary>Site root of an existing mapping (for native browse authorization), or <c>null</c> when not found.</summary>
    Task<Guid?> GetMappingSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Site root of existing guidance (for native browse authorization), or <c>null</c> when not found.</summary>
    Task<Guid?> GetGuidanceSiteRootKeyAsync(Guid id, CancellationToken cancellationToken = default);

    ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey);
}
