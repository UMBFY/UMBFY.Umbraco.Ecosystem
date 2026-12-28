using System.Collections.Concurrent;
using System.Data.Common;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>Thread-safe fake store for service/resolver unit tests (no database).</summary>
internal sealed class InMemorySemanticMappingStore : ISemanticMappingStore
{
    private readonly ConcurrentDictionary<Guid, SemanticMappingDto> _mappings = new();
    private readonly ConcurrentDictionary<Guid, SemanticGuidanceDto> _guidance = new();
    private readonly ConcurrentBag<SemanticAuditDto> _audit = [];
    private readonly Lock _importLock = new();

    public IReadOnlyList<SemanticAuditDto> AuditTrail => _audit.ToArray();

    /// <summary>When set, <see cref="ApplyImportAsync"/> fails after this many row writes and rolls back (simulates a DB fault).</summary>
    public int? FailImportAfterRows { get; set; }

    public Task<IReadOnlyList<SemanticMappingDto>> ListMappingsAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<SemanticMappingDto> query = _mappings.Values;
        if (siteRootKey is Guid site)
            query = query.Where(m => m.SiteRootKey == site);
        if (contentTypeKey is Guid type)
            query = query.Where(m => m.ContentTypeKey == type);
        return Task.FromResult<IReadOnlyList<SemanticMappingDto>>(
            query.OrderBy(m => m.ContentTypeAlias).ThenBy(m => m.Role).ThenBy(m => m.Culture).ToArray());
    }

    public Task<SemanticMappingDto?> GetMappingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _mappings.TryGetValue(id, out SemanticMappingDto? dto);
        return Task.FromResult(Clone(dto));
    }

    public Task<SemanticMappingDto?> FindMappingAsync(
        Guid siteRootKey,
        string scopeKind,
        Guid contentTypeKey,
        string culture,
        string role,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        culture = NPocoSemanticMappingStore.NormalizeCulture(culture);
        SemanticMappingDto? hit = _mappings.Values.FirstOrDefault(m =>
            m.SiteRootKey == siteRootKey
            && m.ScopeKind == scopeKind
            && m.ContentTypeKey == contentTypeKey
            && string.Equals(m.Culture, culture, StringComparison.OrdinalIgnoreCase)
            && string.Equals(m.Role, role, StringComparison.Ordinal));
        return Task.FromResult(Clone(hit));
    }

    public Task InsertMappingAsync(SemanticMappingDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
        if (!_mappings.TryAdd(dto.Id, Clone(dto)!))
            throw new InvalidOperationException("Duplicate mapping id.");
        return Task.CompletedTask;
    }

    public Task<bool> UpdateMappingAsync(SemanticMappingDto dto, int expectedRevision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
        if (!_mappings.TryGetValue(dto.Id, out SemanticMappingDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _mappings[dto.Id] = Clone(dto)!;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteMappingAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_mappings.TryGetValue(id, out SemanticMappingDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        return Task.FromResult(_mappings.TryRemove(id, out _));
    }

    public Task<IReadOnlyList<SemanticGuidanceDto>> ListGuidanceAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<SemanticGuidanceDto> query = _guidance.Values;
        if (siteRootKey is Guid site)
            query = query.Where(g => g.SiteRootKey == site);
        if (contentTypeKey is Guid type)
            query = query.Where(g => g.ContentTypeKey == type);
        return Task.FromResult<IReadOnlyList<SemanticGuidanceDto>>(
            query.OrderBy(g => g.ContentTypeAlias).ThenBy(g => g.Role).ToArray());
    }

    public Task<SemanticGuidanceDto?> GetGuidanceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _guidance.TryGetValue(id, out SemanticGuidanceDto? dto);
        return Task.FromResult(Clone(dto));
    }

    public Task InsertGuidanceAsync(SemanticGuidanceDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
        if (!_guidance.TryAdd(dto.Id, Clone(dto)!))
            throw new InvalidOperationException("Duplicate guidance id.");
        return Task.CompletedTask;
    }

    public Task<bool> UpdateGuidanceAsync(SemanticGuidanceDto dto, int expectedRevision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
        if (!_guidance.TryGetValue(dto.Id, out SemanticGuidanceDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _guidance[dto.Id] = Clone(dto)!;
        return Task.FromResult(true);
    }

    public Task<bool> DeleteGuidanceAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_guidance.TryGetValue(id, out SemanticGuidanceDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        return Task.FromResult(_guidance.TryRemove(id, out _));
    }

    public Task AppendAuditAsync(SemanticAuditDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        _audit.Add(dto);
        return Task.CompletedTask;
    }

    public Task ApplyImportAsync(
        IReadOnlyList<SemanticMappingDto> mappings,
        IReadOnlyList<SemanticGuidanceDto> guidance,
        IReadOnlyList<SemanticAuditDto> audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        ArgumentNullException.ThrowIfNull(guidance);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_importLock)
        {
            List<Guid> writtenMappings = [];
            List<Guid> writtenGuidance = [];
            int written = 0;
            try
            {
                foreach (SemanticMappingDto dto in mappings)
                {
                    ThrowIfInjectedFailure(written++);
                    dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
                    bool duplicate = _mappings.Values.Any(m =>
                        m.SiteRootKey == dto.SiteRootKey && m.ScopeKind == dto.ScopeKind
                        && m.ContentTypeKey == dto.ContentTypeKey
                        && string.Equals(m.Culture, dto.Culture, StringComparison.OrdinalIgnoreCase)
                        && string.Equals(m.Role, dto.Role, StringComparison.Ordinal));
                    if (duplicate || !_mappings.TryAdd(dto.Id, Clone(dto)!))
                        throw new FakeDbException("Unique constraint violated.");
                    writtenMappings.Add(dto.Id);
                }

                foreach (SemanticGuidanceDto dto in guidance)
                {
                    ThrowIfInjectedFailure(written++);
                    dto.Culture = NPocoSemanticMappingStore.NormalizeCulture(dto.Culture);
                    if (!_guidance.TryAdd(dto.Id, Clone(dto)!))
                        throw new FakeDbException("Unique constraint violated.");
                    writtenGuidance.Add(dto.Id);
                }
            }
            catch
            {
                foreach (Guid id in writtenMappings)
                    _mappings.TryRemove(id, out _);
                foreach (Guid id in writtenGuidance)
                    _guidance.TryRemove(id, out _);
                throw;
            }

            foreach (SemanticAuditDto row in audit)
                _audit.Add(row);
        }

        return Task.CompletedTask;
    }

    private void ThrowIfInjectedFailure(int written)
    {
        if (FailImportAfterRows is int limit && written >= limit)
            throw new FakeDbException("Simulated database failure.");
    }

    private static SemanticMappingDto? Clone(SemanticMappingDto? dto) =>
        dto is null
            ? null
            : new SemanticMappingDto
            {
                Id = dto.Id,
                SiteRootKey = dto.SiteRootKey,
                ScopeKind = dto.ScopeKind,
                ContentTypeKey = dto.ContentTypeKey,
                ContentTypeAlias = dto.ContentTypeAlias,
                Culture = dto.Culture,
                Role = dto.Role,
                Disposition = dto.Disposition,
                PropertyTypeKey = dto.PropertyTypeKey,
                PropertyAlias = dto.PropertyAlias,
                Source = dto.Source,
                BindingFingerprint = dto.BindingFingerprint,
                Status = dto.Status,
                Revision = dto.Revision,
                CreatedUtc = dto.CreatedUtc,
                CreatedBy = dto.CreatedBy,
                UpdatedUtc = dto.UpdatedUtc,
                UpdatedBy = dto.UpdatedBy,
            };

    private static SemanticGuidanceDto? Clone(SemanticGuidanceDto? dto) =>
        dto is null
            ? null
            : new SemanticGuidanceDto
            {
                Id = dto.Id,
                SiteRootKey = dto.SiteRootKey,
                ScopeKind = dto.ScopeKind,
                ContentTypeKey = dto.ContentTypeKey,
                ContentTypeAlias = dto.ContentTypeAlias,
                Culture = dto.Culture,
                Role = dto.Role,
                GuidanceText = dto.GuidanceText,
                MaxLength = dto.MaxLength,
                Revision = dto.Revision,
                CreatedUtc = dto.CreatedUtc,
                CreatedBy = dto.CreatedBy,
                UpdatedUtc = dto.UpdatedUtc,
                UpdatedBy = dto.UpdatedBy,
            };
}

internal sealed class FakeDbException(string message) : DbException(message);
