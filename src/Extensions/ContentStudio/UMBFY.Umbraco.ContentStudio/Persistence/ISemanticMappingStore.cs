using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface ISemanticMappingStore
{
    Task<IReadOnlyList<SemanticMappingDto>> ListMappingsAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default);

    Task<SemanticMappingDto?> GetMappingAsync(Guid id, CancellationToken cancellationToken = default);

    Task<SemanticMappingDto?> FindMappingAsync(
        Guid siteRootKey,
        string scopeKind,
        Guid contentTypeKey,
        string culture,
        string role,
        CancellationToken cancellationToken = default);

    Task InsertMappingAsync(SemanticMappingDto dto, CancellationToken cancellationToken = default);

    /// <summary>Returns false when the expected revision no longer matches (caller should surface 409).</summary>
    Task<bool> UpdateMappingAsync(SemanticMappingDto dto, int expectedRevision, CancellationToken cancellationToken = default);

    Task<bool> DeleteMappingAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SemanticGuidanceDto>> ListGuidanceAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default);

    Task<SemanticGuidanceDto?> GetGuidanceAsync(Guid id, CancellationToken cancellationToken = default);

    Task InsertGuidanceAsync(SemanticGuidanceDto dto, CancellationToken cancellationToken = default);

    Task<bool> UpdateGuidanceAsync(SemanticGuidanceDto dto, int expectedRevision, CancellationToken cancellationToken = default);

    Task<bool> DeleteGuidanceAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default);

    Task AppendAuditAsync(SemanticAuditDto dto, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts every imported mapping, guidance row and audit row in one transaction that completes once. When any
    /// insert fails nothing is written and the exception propagates.
    /// </summary>
    Task ApplyImportAsync(
        IReadOnlyList<SemanticMappingDto> mappings,
        IReadOnlyList<SemanticGuidanceDto> guidance,
        IReadOnlyList<SemanticAuditDto> audit,
        CancellationToken cancellationToken = default);
}
