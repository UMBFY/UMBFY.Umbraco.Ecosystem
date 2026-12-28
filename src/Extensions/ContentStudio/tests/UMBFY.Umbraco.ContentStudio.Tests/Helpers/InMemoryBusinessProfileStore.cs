using System.Collections.Concurrent;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

internal sealed class InMemoryBusinessProfileStore : IBusinessProfileStore
{
    private readonly ConcurrentDictionary<Guid, BusinessProfileDto> _profiles = new();
    private readonly ConcurrentDictionary<Guid, BusinessSiteAssignmentDto> _assignments = new();
    private readonly ConcurrentDictionary<Guid, BusinessCultureOverrideDto> _cultures = new();
    private readonly ConcurrentDictionary<Guid, KnowledgeSourceDto> _knowledge = new();
    private readonly ConcurrentBag<BusinessAuditDto> _audit = [];

    public IReadOnlyList<BusinessAuditDto> AuditTrail => _audit.ToArray();

    public Task<IReadOnlyList<BusinessProfileDto>> ListProfilesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<BusinessProfileDto>>(
            _profiles.Values.OrderBy(p => p.DisplayName).Select(Clone).ToArray()!);
    }

    public Task<BusinessProfileDto?> GetProfileAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _profiles.TryGetValue(id, out BusinessProfileDto? dto);
        return Task.FromResult(Clone(dto));
    }

    public Task<BusinessProfileDto?> FindProfileByNameAsync(string displayName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BusinessProfileDto? hit = _profiles.Values.FirstOrDefault(p =>
            string.Equals(p.DisplayName, displayName, StringComparison.Ordinal));
        return Task.FromResult(Clone(hit));
    }

    public Task InsertProfileAsync(BusinessProfileDto dto, BusinessAuditDto audit, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_profiles.TryAdd(dto.Id, Clone(dto)!))
            throw new InvalidOperationException("Duplicate profile id.");
        _audit.Add(Clone(audit)!);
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
        if (!_profiles.TryGetValue(dto.Id, out BusinessProfileDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _profiles[dto.Id] = Clone(dto)!;
        _audit.Add(Clone(audit)!);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessSiteAssignmentDto>> ListAssignmentsAsync(
        Guid? profileId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<BusinessSiteAssignmentDto> query = _assignments.Values;
        if (profileId is Guid profile)
            query = query.Where(a => a.ProfileId == profile);
        return Task.FromResult<IReadOnlyList<BusinessSiteAssignmentDto>>(
            query.OrderByDescending(a => a.UpdatedUtc).Select(Clone).ToArray()!);
    }

    public Task<BusinessSiteAssignmentDto?> GetAssignmentBySiteAsync(
        Guid siteRootKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BusinessSiteAssignmentDto? hit = _assignments.Values.FirstOrDefault(a => a.SiteRootKey == siteRootKey);
        return Task.FromResult(Clone(hit));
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

        if (!_profiles.TryGetValue(dto.ProfileId, out BusinessProfileDto? profile)
            || (!string.Equals(profile.Status, "Draft", StringComparison.Ordinal)
                && !string.Equals(profile.Status, "Active", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("Profile is not assignable.");
        }

        if (previousForSite is not null)
        {
            if (expectedPreviousRevision is null)
                throw new InvalidOperationException("Expected previous assignment revision is required.");
            if (dto.Id != previousForSite.Id)
                throw new InvalidOperationException("Replacement assignment must preserve the existing assignment id.");
            if (!_assignments.TryGetValue(previousForSite.Id, out BusinessSiteAssignmentDto? current)
                || current.Revision != expectedPreviousRevision.Value
                || current.SiteRootKey != previousForSite.SiteRootKey)
            {
                throw new InvalidOperationException("Concurrent site assignment change.");
            }

            _assignments[previousForSite.Id] = Clone(dto)!;
        }
        else if (!_assignments.TryAdd(dto.Id, Clone(dto)!))
        {
            throw new InvalidOperationException("Duplicate assignment id.");
        }

        _audit.Add(Clone(audit)!);
        return Task.CompletedTask;
    }

    public Task<BusinessSiteAssignmentDto?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _assignments.TryGetValue(id, out BusinessSiteAssignmentDto? dto);
        return Task.FromResult(Clone(dto));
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
        if (!_profiles.TryGetValue(dto.Id, out BusinessProfileDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);

        _profiles[dto.Id] = Clone(dto)!;
        foreach (Guid id in _assignments.Where(kv => kv.Value.ProfileId == dto.Id).Select(kv => kv.Key).ToArray())
            _assignments.TryRemove(id, out _);
        _audit.Add(Clone(profileAudit)!);
        foreach (BusinessAuditDto audit in assignmentAudits)
            _audit.Add(Clone(audit)!);
        _ = assignments;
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
        if (!_assignments.TryGetValue(id, out BusinessSiteAssignmentDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _assignments.TryRemove(id, out _);
        _audit.Add(Clone(audit)!);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessCultureOverrideDto>> ListCultureOverridesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<BusinessCultureOverrideDto>>(
            _cultures.Values.Where(c => c.ProfileId == profileId).OrderBy(c => c.Culture).Select(Clone).ToArray()!);
    }

    public Task<BusinessCultureOverrideDto?> GetCultureOverrideAsync(
        Guid profileId,
        string culture,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        BusinessCultureOverrideDto? hit = _cultures.Values.FirstOrDefault(c =>
            c.ProfileId == profileId && string.Equals(c.Culture, culture, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(Clone(hit));
    }

    public Task InsertCultureOverrideAsync(
        BusinessCultureOverrideDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_cultures.TryAdd(dto.Id, Clone(dto)!))
            throw new InvalidOperationException("Duplicate culture override id.");
        _audit.Add(Clone(audit)!);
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
        if (!_cultures.TryGetValue(dto.Id, out BusinessCultureOverrideDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _cultures[dto.Id] = Clone(dto)!;
        _audit.Add(Clone(audit)!);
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
        if (!_cultures.TryGetValue(id, out BusinessCultureOverrideDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _cultures.TryRemove(id, out _);
        _audit.Add(Clone(audit)!);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<KnowledgeSourceDto>> ListKnowledgeSourcesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<KnowledgeSourceDto>>(
            _knowledge.Values.Where(k => k.ProfileId == profileId).OrderByDescending(k => k.UpdatedUtc).Select(Clone).ToArray()!);
    }

    public Task<KnowledgeSourceDto?> GetKnowledgeSourceAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _knowledge.TryGetValue(id, out KnowledgeSourceDto? dto);
        return Task.FromResult(Clone(dto));
    }

    public Task InsertKnowledgeSourceAsync(
        KnowledgeSourceDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audit);
        cancellationToken.ThrowIfCancellationRequested();
        if (!_knowledge.TryAdd(dto.Id, Clone(dto)!))
            throw new InvalidOperationException("Duplicate knowledge source id.");
        _audit.Add(Clone(audit)!);
        return Task.CompletedTask;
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
        if (!_knowledge.TryGetValue(dto.Id, out KnowledgeSourceDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _knowledge[dto.Id] = Clone(dto)!;
        _audit.Add(Clone(audit)!);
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
        if (!_knowledge.TryGetValue(id, out KnowledgeSourceDto? existing) || existing.Revision != expectedRevision)
            return Task.FromResult(false);
        _knowledge.TryRemove(id, out _);
        _audit.Add(Clone(audit)!);
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<BusinessAuditDto>> ListAuditAsync(
        Guid? profileId = null,
        int take = 100,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IEnumerable<BusinessAuditDto> query = _audit;
        if (profileId is Guid profile)
            query = query.Where(a => a.ProfileId == profile);
        return Task.FromResult<IReadOnlyList<BusinessAuditDto>>(
            query.OrderByDescending(a => a.OccurredUtc).Take(Math.Clamp(take, 1, 500)).Select(Clone).ToArray()!);
    }

    private static BusinessProfileDto? Clone(BusinessProfileDto? dto) => dto is null
        ? null
        : new BusinessProfileDto
        {
            Id = dto.Id,
            DisplayName = dto.DisplayName,
            Status = dto.Status,
            BusinessDocumentJson = dto.BusinessDocumentJson,
            BrandDocumentJson = dto.BrandDocumentJson,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };

    private static BusinessSiteAssignmentDto? Clone(BusinessSiteAssignmentDto? dto) => dto is null
        ? null
        : new BusinessSiteAssignmentDto
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SiteRootKey = dto.SiteRootKey,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };

    private static BusinessCultureOverrideDto? Clone(BusinessCultureOverrideDto? dto) => dto is null
        ? null
        : new BusinessCultureOverrideDto
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            Culture = dto.Culture,
            BusinessDocumentJson = dto.BusinessDocumentJson,
            BrandDocumentJson = dto.BrandDocumentJson,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };

    private static KnowledgeSourceDto? Clone(KnowledgeSourceDto? dto) => dto is null
        ? null
        : new KnowledgeSourceDto
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SourceKind = dto.SourceKind,
            ContentKey = dto.ContentKey,
            SiteRootKey = dto.SiteRootKey,
            Culture = dto.Culture,
            DisplayLabel = dto.DisplayLabel,
            ManualText = dto.ManualText,
            SourceRevision = dto.SourceRevision,
            ExtractedUtc = dto.ExtractedUtc,
            ContentFingerprint = dto.ContentFingerprint,
            LastError = dto.LastError,
            ItemCount = dto.ItemCount,
            Status = dto.Status,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };

    private static BusinessAuditDto? Clone(BusinessAuditDto? dto) => dto is null
        ? null
        : new BusinessAuditDto
        {
            Id = dto.Id,
            OccurredUtc = dto.OccurredUtc,
            ActorKey = dto.ActorKey,
            Action = dto.Action,
            EntityKind = dto.EntityKind,
            EntityId = dto.EntityId,
            ProfileId = dto.ProfileId,
            SiteRootKey = dto.SiteRootKey,
            Detail = dto.Detail,
        };
}
