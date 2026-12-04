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

    Task<SemanticImportApplyResult> ApplyImportAsync(
        SemanticMappingExportDocument document,
        Guid actorKey,
        CancellationToken cancellationToken = default);

    ContentTypeProfile? FindType(SchemaSnapshot schema, Guid contentTypeKey);
}
