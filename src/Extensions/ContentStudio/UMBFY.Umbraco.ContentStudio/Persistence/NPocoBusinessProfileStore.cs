using NPoco;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoBusinessProfileStore : IBusinessProfileStore
{
    private static readonly string Profiles = ContentStudioPersistenceConstants.BusinessProfileTableName;
    private static readonly string Assignments = ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName;
    private static readonly string Cultures = ContentStudioPersistenceConstants.BusinessCultureOverrideTableName;
    private static readonly string Knowledge = ContentStudioPersistenceConstants.KnowledgeSourceTableName;
    private static readonly string Audit = ContentStudioPersistenceConstants.BusinessAuditTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoBusinessProfileStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));
    }

    public Task<IReadOnlyList<BusinessProfileDto>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        List<BusinessProfileDto> rows = scope.Database.Fetch<BusinessProfileDto>(
            $"SELECT * FROM {Profiles} ORDER BY displayName ASC");
        scope.Complete();
        return Task.FromResult<IReadOnlyList<BusinessProfileDto>>(rows);
    }

    public Task<BusinessProfileDto?> GetProfileAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BusinessProfileDto? row = scope.Database.SingleOrDefaultById<BusinessProfileDto>(id);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task<BusinessProfileDto?> FindProfileByNameAsync(string displayName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BusinessProfileDto? row = scope.Database.FirstOrDefault<BusinessProfileDto>(
            $"SELECT * FROM {Profiles} WHERE displayName = @0",
            displayName);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task InsertProfileAsync(BusinessProfileDto dto, BusinessAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> UpdateProfileAsync(
        BusinessProfileDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Profiles}
SET displayName = @0, status = @1, businessDocumentJson = @2, brandDocumentJson = @3,
    revision = @4, updatedUtc = @5, updatedBy = @6
WHERE id = @7 AND revision = @8",
            dto.DisplayName,
            dto.Status,
            dto.BusinessDocumentJson,
            dto.BrandDocumentJson,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessSiteAssignmentDto>> ListAssignmentsAsync(
        Guid? profileId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        Sql sql = new Sql($"SELECT * FROM {Assignments} WHERE 1=1");
        if (profileId is Guid profile)
            sql = sql.Append(" AND profileId = @0", profile);
        sql = sql.Append(" ORDER BY updatedUtc DESC");
        List<BusinessSiteAssignmentDto> rows = scope.Database.Fetch<BusinessSiteAssignmentDto>(sql);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<BusinessSiteAssignmentDto>>(rows);
    }

    public Task<BusinessSiteAssignmentDto?> GetAssignmentBySiteAsync(
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BusinessSiteAssignmentDto? row = scope.Database.FirstOrDefault<BusinessSiteAssignmentDto>(
            $"SELECT * FROM {Assignments} WHERE siteRootKey = @0",
            siteRootKey);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task UpsertAssignmentAsync(
        BusinessSiteAssignmentDto dto,
        BusinessSiteAssignmentDto? previousForSite,
        int? expectedPreviousRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();

        // Refuse to attach an archived profile (closes archive-vs-assign races).
        string? status = scope.Database.ExecuteScalar<string?>(
            $"SELECT status FROM {Profiles} WHERE id = @0",
            dto.ProfileId);
        if (status is null
            || (!string.Equals(status, "Draft", StringComparison.Ordinal)
                && !string.Equals(status, "Active", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("Profile is not assignable.");
        }

        if (previousForSite is not null)
        {
            if (expectedPreviousRevision is null)
                throw new InvalidOperationException("Expected previous assignment revision is required.");
            if (dto.Id != previousForSite.Id)
                throw new InvalidOperationException("Replacement assignment must preserve the existing assignment id.");

            // Preserve stable concurrency identity: update in place and bump revision.
            int updated = scope.Database.Execute(
                $@"UPDATE {Assignments}
SET profileId = @0, siteRootKey = @1, revision = @2, updatedUtc = @3, updatedBy = @4
WHERE id = @5 AND revision = @6 AND siteRootKey = @7",
                dto.ProfileId,
                dto.SiteRootKey,
                dto.Revision,
                dto.UpdatedUtc,
                dto.UpdatedBy,
                previousForSite.Id,
                expectedPreviousRevision.Value,
                previousForSite.SiteRootKey);
            if (updated != 1)
                throw new InvalidOperationException("Concurrent site assignment change.");
        }
        else
        {
            scope.Database.Insert(dto);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<BusinessSiteAssignmentDto?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BusinessSiteAssignmentDto? row = scope.Database.SingleOrDefaultById<BusinessSiteAssignmentDto>(id);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task<bool> ArchiveProfileClearingAssignmentsAsync(
        BusinessProfileDto dto,
        int expectedRevision,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        BusinessAuditDto profileAudit,
        IReadOnlyList<BusinessAuditDto> assignmentAudits,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(assignments);
        ArgumentNullException.ThrowIfNull(profileAudit);
        ArgumentNullException.ThrowIfNull(assignmentAudits);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Profiles}
SET displayName = @0, status = @1, businessDocumentJson = @2, brandDocumentJson = @3,
    revision = @4, updatedUtc = @5, updatedBy = @6
WHERE id = @7 AND revision = @8",
            dto.DisplayName,
            dto.Status,
            dto.BusinessDocumentJson,
            dto.BrandDocumentJson,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        // Delete every assignment for this profile (not only the pre-read snapshot) so a concurrent
        // assign cannot leave an archived profile attached to a website. Snapshot is used for audit only.
        _ = assignments;
        scope.Database.Execute($"DELETE FROM {Assignments} WHERE profileId = @0", dto.Id);

        scope.Database.Insert(profileAudit);
        foreach (BusinessAuditDto audit in assignmentAudits)
            scope.Database.Insert(audit);

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAssignmentAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {Assignments} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessCultureOverrideDto>> ListCultureOverridesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        List<BusinessCultureOverrideDto> rows = scope.Database.Fetch<BusinessCultureOverrideDto>(
            $"SELECT * FROM {Cultures} WHERE profileId = @0 ORDER BY culture ASC",
            profileId);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<BusinessCultureOverrideDto>>(rows);
    }

    public Task<BusinessCultureOverrideDto?> GetCultureOverrideAsync(
        Guid profileId,
        string culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        BusinessCultureOverrideDto? row = scope.Database.FirstOrDefault<BusinessCultureOverrideDto>(
            $"SELECT * FROM {Cultures} WHERE profileId = @0 AND culture = @1",
            profileId,
            culture);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task InsertCultureOverrideAsync(
        BusinessCultureOverrideDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> UpdateCultureOverrideAsync(
        BusinessCultureOverrideDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Cultures}
SET businessDocumentJson = @0, brandDocumentJson = @1, revision = @2, updatedUtc = @3, updatedBy = @4
WHERE id = @5 AND revision = @6",
            (object?)dto.BusinessDocumentJson ?? DBNull.Value,
            (object?)dto.BrandDocumentJson ?? DBNull.Value,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteCultureOverrideAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {Cultures} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<KnowledgeSourceDto>> ListKnowledgeSourcesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        List<KnowledgeSourceDto> rows = scope.Database.Fetch<KnowledgeSourceDto>(
            $"SELECT * FROM {Knowledge} WHERE profileId = @0 ORDER BY updatedUtc DESC",
            profileId);
        scope.Complete();
        rows.ForEach(WithoutOwnKey);
        return Task.FromResult<IReadOnlyList<KnowledgeSourceDto>>(rows);
    }

    public Task<KnowledgeSourceDto?> GetKnowledgeSourceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        KnowledgeSourceDto? row = scope.Database.SingleOrDefaultById<KnowledgeSourceDto>(id);
        scope.Complete();
        if (row is not null)
            WithoutOwnKey(row);
        return Task.FromResult(row);
    }

    public Task InsertKnowledgeSourceAsync(
        KnowledgeSourceDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        dto.ContentKey = StoredContentKey(dto);
        try
        {
            scope.Database.Insert(dto);
        }
        finally
        {
            WithoutOwnKey(dto);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.CompletedTask;
    }

    /// <summary>
    /// The unique index is profile, kind, page and language. A text has no page, so it is stored under its own id;
    /// otherwise a profile could hold one text per language. Rows from before keep the empty key.
    /// </summary>
    private static Guid StoredContentKey(KnowledgeSourceDto dto) =>
        dto.SourceKind == KnowledgeSourceKind.Manual ? dto.Id : dto.ContentKey;

    /// <summary>Everywhere outside this store a text has no page.</summary>
    private static void WithoutOwnKey(KnowledgeSourceDto dto)
    {
        if (dto.SourceKind == KnowledgeSourceKind.Manual)
            dto.ContentKey = Guid.Empty;
    }

    public Task<bool> UpdateKnowledgeSourceAsync(
        KnowledgeSourceDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $@"UPDATE {Knowledge}
SET sourceKind = @0, contentKey = @1, siteRootKey = @2, culture = @3, displayLabel = @4, manualText = @5,
    sourceRevision = @6, extractedUtc = @7, contentFingerprint = @8, lastError = @9, itemCount = @10,
    status = @11, revision = @12, updatedUtc = @13, updatedBy = @14
WHERE id = @15 AND revision = @16",
            dto.SourceKind,
            StoredContentKey(dto),
            dto.SiteRootKey,
            dto.Culture,
            (object?)dto.DisplayLabel ?? DBNull.Value,
            (object?)dto.ManualText ?? DBNull.Value,
            (object?)dto.SourceRevision ?? DBNull.Value,
            (object?)dto.ExtractedUtc ?? DBNull.Value,
            (object?)dto.ContentFingerprint ?? DBNull.Value,
            (object?)dto.LastError ?? DBNull.Value,
            dto.ItemCount,
            dto.Status,
            dto.Revision,
            dto.UpdatedUtc,
            dto.UpdatedBy,
            dto.Id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteKnowledgeSourceAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {Knowledge} WHERE id = @0 AND revision = @1",
            id,
            expectedRevision);
        if (affected != 1)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        scope.Database.Insert(audit);
        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessAuditDto>> ListAuditAsync(
        Guid? profileId = null,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        take = Math.Clamp(take, 1, 500);
        using IScope scope = _scopeProvider.CreateWriteScope();
        // Provider-agnostic: fetch ordered rows then apply take (audit volume is bounded by retention later).
        List<BusinessAuditDto> rows = scope.Database.Fetch<BusinessAuditDto>(
            profileId is Guid p
                ? new Sql($"SELECT * FROM {Audit} WHERE profileId = @0 ORDER BY occurredUtc DESC", p)
                : new Sql($"SELECT * FROM {Audit} ORDER BY occurredUtc DESC"));
        scope.Complete();
        return Task.FromResult<IReadOnlyList<BusinessAuditDto>>(rows.Take(take).ToArray());
    }
}
