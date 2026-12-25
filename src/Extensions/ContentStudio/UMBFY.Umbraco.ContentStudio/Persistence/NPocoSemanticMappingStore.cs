using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoSemanticMappingStore : ISemanticMappingStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoSemanticMappingStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<IReadOnlyList<SemanticMappingDto>> ListMappingsAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        Sql sql = new Sql($"SELECT * FROM {ContentStudioPersistenceConstants.MappingTableName} WHERE 1=1");
        if (siteRootKey is Guid site)
            sql = sql.Append(" AND siteRootKey = @0", site);
        if (contentTypeKey is Guid type)
            sql = sql.Append(" AND contentTypeKey = @0", type);
        sql = sql.Append(" ORDER BY contentTypeAlias ASC, role ASC, culture ASC");
        List<SemanticMappingDto> rows = scope.Database.Fetch<SemanticMappingDto>(sql);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<SemanticMappingDto>>(rows);
    }

    public Task<SemanticMappingDto?> GetMappingAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        SemanticMappingDto? row = scope.Database.SingleOrDefaultById<SemanticMappingDto>(id);
        scope.Complete();
        return Task.FromResult(row);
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
        culture = NormalizeCulture(culture);
        using IScope scope = _scopeProvider.CreateWriteScope();
        SemanticMappingDto? row = scope.Database.FirstOrDefault<SemanticMappingDto>(
            $"SELECT * FROM {ContentStudioPersistenceConstants.MappingTableName} WHERE siteRootKey = @0 AND scopeKind = @1 AND contentTypeKey = @2 AND culture = @3 AND role = @4",
            siteRootKey,
            scopeKind,
            contentTypeKey,
            culture,
            role);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task InsertMappingAsync(SemanticMappingDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NormalizeCulture(dto.Culture);
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> UpdateMappingAsync(SemanticMappingDto dto, int expectedRevision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NormalizeCulture(dto.Culture);
        using IScope scope = _scopeProvider.CreateWriteScope();
        // Cast nullable columns through object? so NPoco's params object[] accepts DBNull-equivalent nulls (CS8604).
        int affected = scope.Database.Execute(
            $@"UPDATE {ContentStudioPersistenceConstants.MappingTableName}
SET siteRootKey = @0, scopeKind = @1, contentTypeKey = @2, contentTypeAlias = @3, culture = @4, role = @5,
    disposition = @6, propertyTypeKey = @7, propertyAlias = @8, source = @9, bindingFingerprint = @10,
    status = @11, revision = @12, updatedUtc = @13, updatedBy = @14
WHERE id = @15 AND revision = @16",
            dto.SiteRootKey,
            dto.ScopeKind,
            dto.ContentTypeKey,
            dto.ContentTypeAlias,
            dto.Culture,
            dto.Role,
            dto.Disposition,
            (object?)dto.PropertyTypeKey ?? DBNull.Value,
            (object?)dto.PropertyAlias ?? DBNull.Value,
            dto.Source,
            dto.BindingFingerprint,
            dto.Status,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> DeleteMappingAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {ContentStudioPersistenceConstants.MappingTableName} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<IReadOnlyList<SemanticGuidanceDto>> ListGuidanceAsync(
        Guid? siteRootKey = null,
        Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        Sql sql = new Sql($"SELECT * FROM {ContentStudioPersistenceConstants.GuidanceTableName} WHERE 1=1");
        if (siteRootKey is Guid site)
            sql = sql.Append(" AND siteRootKey = @0", site);
        if (contentTypeKey is Guid type)
            sql = sql.Append(" AND contentTypeKey = @0", type);
        sql = sql.Append(" ORDER BY contentTypeAlias ASC, role ASC");
        List<SemanticGuidanceDto> rows = scope.Database.Fetch<SemanticGuidanceDto>(sql);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<SemanticGuidanceDto>>(rows);
    }

    public Task<SemanticGuidanceDto?> GetGuidanceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        SemanticGuidanceDto? row = scope.Database.SingleOrDefaultById<SemanticGuidanceDto>(id);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task InsertGuidanceAsync(SemanticGuidanceDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NormalizeCulture(dto.Culture);
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> UpdateGuidanceAsync(SemanticGuidanceDto dto, int expectedRevision, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        dto.Culture = NormalizeCulture(dto.Culture);
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {ContentStudioPersistenceConstants.GuidanceTableName}
SET siteRootKey = @0, scopeKind = @1, contentTypeKey = @2, contentTypeAlias = @3, culture = @4, role = @5,
    guidanceText = @6, maxLength = @7, revision = @8, updatedUtc = @9, updatedBy = @10
WHERE id = @11 AND revision = @12",
            dto.SiteRootKey,
            dto.ScopeKind,
            dto.ContentTypeKey,
            dto.ContentTypeAlias,
            dto.Culture,
            dto.Role,
            dto.GuidanceText,
            (object?)dto.MaxLength ?? DBNull.Value,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task<bool> DeleteGuidanceAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {ContentStudioPersistenceConstants.GuidanceTableName} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        scope.Complete();
        return Task.FromResult(affected == 1);
    }

    public Task AppendAuditAsync(SemanticAuditDto dto, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Complete();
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

        using IScope scope = _scopeProvider.CreateWriteScope();
        foreach (SemanticMappingDto dto in mappings)
        {
            dto.Culture = NormalizeCulture(dto.Culture);
            scope.Database.Insert(dto);
        }

        foreach (SemanticGuidanceDto dto in guidance)
        {
            dto.Culture = NormalizeCulture(dto.Culture);
            scope.Database.Insert(dto);
        }

        foreach (SemanticAuditDto dto in audit)
            scope.Database.Insert(dto);

        scope.Complete();
        return Task.CompletedTask;
    }

    internal static string NormalizeCulture(string? culture) =>
        string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
}
