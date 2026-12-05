using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class BusinessProfileService : IBusinessProfileService
{
    private readonly IBusinessProfileStore _store;
    private readonly IContentStudioAccessService _access;

    public BusinessProfileService(IBusinessProfileStore store, IContentStudioAccessService access)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    public async Task<IReadOnlyList<BusinessProfileView>> ListAsync(IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        IReadOnlyList<BusinessProfileDto> profiles = await _store.ListProfilesAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var views = new List<BusinessProfileView>(profiles.Count);
        foreach (BusinessProfileDto profile in profiles)
        {
            List<BusinessSiteAssignmentDto> profileAssignments = assignments
                .Where(a => a.ProfileId == profile.Id)
                .ToList();
            if (!await CanSeeProfileAsync(user, profileAssignments, cancellationToken).ConfigureAwait(false))
                continue;
            views.Add(ToView(profile, profileAssignments));
        }

        return views;
    }

    public async Task<BusinessProfileView?> GetAsync(Guid id, IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        BusinessProfileDto? profile = await _store.GetProfileAsync(id, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return null;

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (!await CanSeeProfileAsync(user, assignments, cancellationToken).ConfigureAwait(false))
            return null;

        return ToView(profile, assignments);
    }

    public async Task<BusinessProfileView?> GetBySiteAsync(
        Guid siteRootKey,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        if (siteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");
        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? assignment = await _store.GetAssignmentBySiteAsync(siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        if (assignment is null)
            return null;

        return await GetAsync(assignment.ProfileId, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessProfileView> CreateAsync(
        BusinessProfileCreateRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        string displayName = RequireDisplayName(request.DisplayName);
        string status = NormalizeStatus(request.Status ?? BusinessProfileStatus.Draft);
        BusinessDocument business = request.Business ?? new BusinessDocument();
        BrandDocument brand = request.Brand ?? new BrandDocument();
        ValidateDocuments(business, brand);

        if (await _store.FindProfileByNameAsync(displayName, cancellationToken).ConfigureAwait(false) is not null)
            throw new BusinessProfileValidationException($"A business profile named '{displayName}' already exists.");

        DateTime now = DateTime.UtcNow;
        var dto = new BusinessProfileDto
        {
            Id = Guid.NewGuid(),
            DisplayName = displayName,
            Status = status,
            BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(business),
            BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(brand),
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = user.Key,
            UpdatedUtc = now,
            UpdatedBy = user.Key,
        };

        await _store.InsertProfileAsync(
            dto,
            Audit(BusinessAuditAction.ProfileCreate, BusinessAuditEntityKind.Profile, dto.Id, dto.Id, Guid.Empty, user.Key, now, displayName),
            cancellationToken).ConfigureAwait(false);

        return ToView(dto, []);
    }

    public async Task<BusinessProfileView> UpdateAsync(
        Guid id,
        BusinessProfileUpdateRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessProfileDto existing = await RequireProfileAsync(id, cancellationToken).ConfigureAwait(false);
        await EnsureCanManageProfileAsync(user, id, cancellationToken).ConfigureAwait(false);

        string displayName = RequireDisplayName(request.DisplayName);
        string status = NormalizeStatus(request.Status);
        BusinessDocument business = request.Business
            ?? BusinessProfileDocumentSerializer.DeserializeBusiness(existing.BusinessDocumentJson);
        BrandDocument brand = BusinessProfileDocumentSerializer.DeserializeBrand(existing.BrandDocumentJson);
        ValidateDocuments(business, brand);

        BusinessProfileDto? nameOwner = await _store.FindProfileByNameAsync(displayName, cancellationToken).ConfigureAwait(false);
        if (nameOwner is not null && nameOwner.Id != id)
            throw new BusinessProfileValidationException($"A business profile named '{displayName}' already exists.");

        int expected = request.ExpectedRevision;
        existing.DisplayName = displayName;
        existing.Status = status;
        existing.BusinessDocumentJson = BusinessProfileDocumentSerializer.SerializeBusiness(business);
        existing.Revision = expected + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = user.Key;

        bool updated = await _store.UpdateProfileAsync(
            existing,
            expected,
            Audit(
                BusinessAuditAction.ProfileUpdate,
                BusinessAuditEntityKind.Profile,
                existing.Id,
                existing.Id,
                Guid.Empty,
                user.Key,
                existing.UpdatedUtc,
                displayName),
            cancellationToken).ConfigureAwait(false);
        if (!updated)
            throw new BusinessProfileConcurrencyException("The business profile was changed by another user.");

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return ToView(existing, assignments);
    }

    public async Task<BusinessProfileView> UpdateBrandAsync(
        Guid id,
        BrandDocumentUpdateRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessProfileDto existing = await RequireProfileAsync(id, cancellationToken).ConfigureAwait(false);
        await EnsureCanManageProfileAsync(user, id, cancellationToken).ConfigureAwait(false);

        BrandDocument brand = request.Brand ?? throw new BusinessProfileValidationException("Brand document is required.");
        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(existing.BusinessDocumentJson);
        ValidateDocuments(business, brand);

        int expected = request.ExpectedRevision;
        existing.BrandDocumentJson = BusinessProfileDocumentSerializer.SerializeBrand(brand);
        existing.Revision = expected + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = user.Key;

        bool updated = await _store.UpdateProfileAsync(
            existing,
            expected,
            Audit(
                BusinessAuditAction.BrandUpdate,
                BusinessAuditEntityKind.Brand,
                existing.Id,
                existing.Id,
                Guid.Empty,
                user.Key,
                existing.UpdatedUtc,
                existing.DisplayName),
            cancellationToken).ConfigureAwait(false);
        if (!updated)
            throw new BusinessProfileConcurrencyException("The business profile was changed by another user.");

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return ToView(existing, assignments);
    }

    public async Task<BusinessProfileView> ArchiveAsync(
        Guid id,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        BusinessProfileDto existing = await RequireProfileAsync(id, cancellationToken).ConfigureAwait(false);
        await EnsureCanManageProfileAsync(user, id, cancellationToken).ConfigureAwait(false);

        existing.Status = BusinessProfileStatus.Archived;
        existing.Revision = expectedRevision + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = user.Key;

        bool updated = await _store.UpdateProfileAsync(
            existing,
            expectedRevision,
            Audit(
                BusinessAuditAction.ProfileArchive,
                BusinessAuditEntityKind.Profile,
                existing.Id,
                existing.Id,
                Guid.Empty,
                user.Key,
                existing.UpdatedUtc,
                existing.DisplayName),
            cancellationToken).ConfigureAwait(false);
        if (!updated)
            throw new BusinessProfileConcurrencyException("The business profile was changed by another user.");

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return ToView(existing, assignments);
    }

    public async Task<BusinessSiteAssignmentView> AssignSiteAsync(
        Guid profileId,
        BusinessSiteAssignmentRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        if (request.SiteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        BusinessProfileDto profile = await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Archived profiles cannot be assigned to websites.");

        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? existing = await _store.GetAssignmentBySiteAsync(request.SiteRootKey, cancellationToken)
            .ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;
        var dto = new BusinessSiteAssignmentDto
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            SiteRootKey = request.SiteRootKey,
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = user.Key,
            UpdatedUtc = now,
            UpdatedBy = user.Key,
        };

        try
        {
            await _store.UpsertAssignmentAsync(
                dto,
                existing,
                Audit(
                    BusinessAuditAction.AssignmentSet,
                    BusinessAuditEntityKind.Assignment,
                    dto.Id,
                    profileId,
                    request.SiteRootKey,
                    user.Key,
                    now,
                    profile.DisplayName),
                cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            throw new BusinessProfileConcurrencyException("The website assignment was changed by another user.");
        }

        return ToAssignmentView(dto);
    }

    public async Task UnassignSiteAsync(
        Guid assignmentId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        IReadOnlyList<BusinessSiteAssignmentDto> all = await _store.ListAssignmentsAsync(cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        BusinessSiteAssignmentDto assignment = all.FirstOrDefault(a => a.Id == assignmentId)
            ?? throw new BusinessProfileNotFoundException("Website assignment was not found.");

        if (!await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the website root.");

        bool deleted = await _store.DeleteAssignmentAsync(
            assignmentId,
            expectedRevision,
            Audit(
                BusinessAuditAction.AssignmentClear,
                BusinessAuditEntityKind.Assignment,
                assignmentId,
                assignment.ProfileId,
                assignment.SiteRootKey,
                user.Key,
                DateTime.UtcNow,
                null),
            cancellationToken).ConfigureAwait(false);
        if (!deleted)
            throw new BusinessProfileConcurrencyException("The website assignment was changed by another user.");
    }

    public async Task<IReadOnlyList<BusinessCultureOverrideView>> ListCultureOverridesAsync(
        Guid profileId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        BusinessProfileDto profile = await RequireVisibleProfileAsync(profileId, user, cancellationToken).ConfigureAwait(false);
        BusinessDocument baselineBusiness = BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson);
        BrandDocument baselineBrand = BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson);
        IReadOnlyList<BusinessCultureOverrideDto> rows = await _store.ListCultureOverridesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        return rows.Select(r => ToCultureView(r, baselineBusiness, baselineBrand)).ToArray();
    }

    public async Task<BusinessCultureOverrideView> UpsertCultureOverrideAsync(
        Guid profileId,
        BusinessCultureOverrideWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessProfileDto profile = await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        await EnsureCanManageProfileAsync(user, profileId, cancellationToken).ConfigureAwait(false);

        string culture = RequireCulture(request.Culture);
        if (request.Business is null && request.Brand is null)
            throw new BusinessProfileValidationException("At least one of business or brand override documents is required.");

        if (request.Business is not null)
            ValidateDocuments(request.Business, new BrandDocument());
        if (request.Brand is not null)
            ValidateDocuments(new BusinessDocument(), request.Brand);

        BusinessCultureOverrideDto? existing = await _store.GetCultureOverrideAsync(profileId, culture, cancellationToken)
            .ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;
        string? businessJson = request.Business is null
            ? existing?.BusinessDocumentJson
            : BusinessProfileDocumentSerializer.SerializeBusiness(request.Business);
        string? brandJson = request.Brand is null
            ? existing?.BrandDocumentJson
            : BusinessProfileDocumentSerializer.SerializeBrand(request.Brand);

        if (existing is null)
        {
            var created = new BusinessCultureOverrideDto
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                Culture = culture,
                BusinessDocumentJson = businessJson,
                BrandDocumentJson = brandJson,
                Revision = 1,
                CreatedUtc = now,
                CreatedBy = user.Key,
                UpdatedUtc = now,
                UpdatedBy = user.Key,
            };
            await _store.InsertCultureOverrideAsync(
                created,
                Audit(
                    BusinessAuditAction.CultureUpsert,
                    BusinessAuditEntityKind.CultureOverride,
                    created.Id,
                    profileId,
                    Guid.Empty,
                    user.Key,
                    now,
                    culture),
                cancellationToken).ConfigureAwait(false);
            return ToCultureView(
                created,
                BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson),
                BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson));
        }

        int expected = request.ExpectedRevision
            ?? throw new BusinessProfileValidationException("ExpectedRevision is required when updating a culture override.");
        existing.BusinessDocumentJson = businessJson;
        existing.BrandDocumentJson = brandJson;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = now;
        existing.UpdatedBy = user.Key;

        bool updated = await _store.UpdateCultureOverrideAsync(
            existing,
            expected,
            Audit(
                BusinessAuditAction.CultureUpsert,
                BusinessAuditEntityKind.CultureOverride,
                existing.Id,
                profileId,
                Guid.Empty,
                user.Key,
                now,
                culture),
            cancellationToken).ConfigureAwait(false);
        if (!updated)
            throw new BusinessProfileConcurrencyException("The culture override was changed by another user.");

        return ToCultureView(
            existing,
            BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson),
            BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson));
    }

    public async Task DeleteCultureOverrideAsync(
        Guid overrideId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        // Locate via profiles list of overrides is expensive; scan assignments of known profiles.
        IReadOnlyList<BusinessProfileDto> profiles = await _store.ListProfilesAsync(cancellationToken).ConfigureAwait(false);
        BusinessCultureOverrideDto? found = null;
        foreach (BusinessProfileDto profile in profiles)
        {
            IReadOnlyList<BusinessCultureOverrideDto> rows = await _store.ListCultureOverridesAsync(profile.Id, cancellationToken)
                .ConfigureAwait(false);
            found = rows.FirstOrDefault(r => r.Id == overrideId);
            if (found is not null)
            {
                await EnsureCanManageProfileAsync(user, profile.Id, cancellationToken).ConfigureAwait(false);
                break;
            }
        }

        if (found is null)
            throw new BusinessProfileNotFoundException("Culture override was not found.");

        bool deleted = await _store.DeleteCultureOverrideAsync(
            overrideId,
            expectedRevision,
            Audit(
                BusinessAuditAction.CultureDelete,
                BusinessAuditEntityKind.CultureOverride,
                overrideId,
                found.ProfileId,
                Guid.Empty,
                user.Key,
                DateTime.UtcNow,
                found.Culture),
            cancellationToken).ConfigureAwait(false);
        if (!deleted)
            throw new BusinessProfileConcurrencyException("The culture override was changed by another user.");
    }

    public async Task<BusinessDocument> GetEffectiveBusinessAsync(
        Guid profileId,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        BusinessProfileDto profile = await RequireVisibleProfileAsync(profileId, user, cancellationToken).ConfigureAwait(false);
        BusinessDocument baseline = BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson);
        if (string.IsNullOrWhiteSpace(culture))
            return baseline;

        BusinessCultureOverrideDto? overlay = await _store.GetCultureOverrideAsync(profileId, culture.Trim(), cancellationToken)
            .ConfigureAwait(false);
        return BusinessProfileDocumentMerge.MergeBusiness(
            baseline,
            BusinessProfileDocumentSerializer.DeserializeOptionalBusiness(overlay?.BusinessDocumentJson));
    }

    public async Task<BrandDocument> GetEffectiveBrandAsync(
        Guid profileId,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        BusinessProfileDto profile = await RequireVisibleProfileAsync(profileId, user, cancellationToken).ConfigureAwait(false);
        BrandDocument baseline = BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson);
        if (string.IsNullOrWhiteSpace(culture))
            return baseline;

        BusinessCultureOverrideDto? overlay = await _store.GetCultureOverrideAsync(profileId, culture.Trim(), cancellationToken)
            .ConfigureAwait(false);
        return BusinessProfileDocumentMerge.MergeBrand(
            baseline,
            BusinessProfileDocumentSerializer.DeserializeOptionalBrand(overlay?.BrandDocumentJson));
    }

    public async Task<IReadOnlyList<KnowledgeSourceView>> ListKnowledgeSourcesAsync(
        Guid profileId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        await RequireVisibleProfileAsync(profileId, user, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<KnowledgeSourceDto> rows = await _store.ListKnowledgeSourcesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        var visible = new List<KnowledgeSourceView>(rows.Count);
        foreach (KnowledgeSourceDto row in rows)
        {
            if (await _access.CanBrowseAsync(user, row.SiteRootKey, cancellationToken).ConfigureAwait(false))
                visible.Add(ToKnowledgeView(row));
        }

        return visible;
    }

    public async Task<KnowledgeSourceView> RegisterKnowledgeSourceAsync(
        Guid profileId,
        KnowledgeSourceWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        await EnsureCanManageProfileAsync(user, profileId, cancellationToken).ConfigureAwait(false);

        (string kind, Guid contentKey, Guid siteRootKey, string culture, string? label, string? manual, string? sourceRevision) =
            ValidateKnowledgeRequest(request);

        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge source website root.");

        DateTime now = DateTime.UtcNow;
        var dto = new KnowledgeSourceDto
        {
            Id = Guid.NewGuid(),
            ProfileId = profileId,
            SourceKind = kind,
            ContentKey = contentKey,
            SiteRootKey = siteRootKey,
            Culture = culture,
            DisplayLabel = label,
            ManualText = manual,
            SourceRevision = sourceRevision,
            ExtractedUtc = null,
            Status = KnowledgeSourceStatus.Registered,
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = user.Key,
            UpdatedUtc = now,
            UpdatedBy = user.Key,
        };

        await _store.InsertKnowledgeSourceAsync(
            dto,
            Audit(
                BusinessAuditAction.KnowledgeRegister,
                BusinessAuditEntityKind.KnowledgeSource,
                dto.Id,
                profileId,
                siteRootKey,
                user.Key,
                now,
                kind),
            cancellationToken).ConfigureAwait(false);

        return ToKnowledgeView(dto);
    }

    public async Task<KnowledgeSourceView> UpdateKnowledgeSourceAsync(
        Guid sourceId,
        KnowledgeSourceWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        KnowledgeSourceDto existing = await _store.GetKnowledgeSourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessProfileNotFoundException("Knowledge source was not found.");
        await EnsureCanManageProfileAsync(user, existing.ProfileId, cancellationToken).ConfigureAwait(false);

        (string kind, Guid contentKey, Guid siteRootKey, string culture, string? label, string? manual, string? sourceRevision) =
            ValidateKnowledgeRequest(request);
        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge source website root.");

        int expected = request.ExpectedRevision
            ?? throw new BusinessProfileValidationException("ExpectedRevision is required when updating a knowledge source.");

        existing.SourceKind = kind;
        existing.ContentKey = contentKey;
        existing.SiteRootKey = siteRootKey;
        existing.Culture = culture;
        existing.DisplayLabel = label;
        existing.ManualText = manual;
        existing.SourceRevision = sourceRevision;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = user.Key;

        bool updated = await _store.UpdateKnowledgeSourceAsync(
            existing,
            expected,
            Audit(
                BusinessAuditAction.KnowledgeUpdate,
                BusinessAuditEntityKind.KnowledgeSource,
                existing.Id,
                existing.ProfileId,
                siteRootKey,
                user.Key,
                existing.UpdatedUtc,
                kind),
            cancellationToken).ConfigureAwait(false);
        if (!updated)
            throw new BusinessProfileConcurrencyException("The knowledge source was changed by another user.");

        return ToKnowledgeView(existing);
    }

    public async Task DeleteKnowledgeSourceAsync(
        Guid sourceId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        KnowledgeSourceDto existing = await _store.GetKnowledgeSourceAsync(sourceId, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessProfileNotFoundException("Knowledge source was not found.");
        await EnsureCanManageProfileAsync(user, existing.ProfileId, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, existing.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge source website root.");

        bool deleted = await _store.DeleteKnowledgeSourceAsync(
            sourceId,
            expectedRevision,
            Audit(
                BusinessAuditAction.KnowledgeDelete,
                BusinessAuditEntityKind.KnowledgeSource,
                sourceId,
                existing.ProfileId,
                existing.SiteRootKey,
                user.Key,
                DateTime.UtcNow,
                existing.SourceKind),
            cancellationToken).ConfigureAwait(false);
        if (!deleted)
            throw new BusinessProfileConcurrencyException("The knowledge source was changed by another user.");
    }

    private async Task<BusinessProfileDto> RequireProfileAsync(Guid id, CancellationToken cancellationToken)
    {
        return await _store.GetProfileAsync(id, cancellationToken).ConfigureAwait(false)
            ?? throw new BusinessProfileNotFoundException("Business profile was not found.");
    }

    private async Task<BusinessProfileDto> RequireVisibleProfileAsync(Guid id, IUser user, CancellationToken cancellationToken)
    {
        BusinessProfileDto profile = await RequireProfileAsync(id, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        if (!await CanSeeProfileAsync(user, assignments, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("You do not have access to this business profile.");
        return profile;
    }

    private async Task EnsureCanManageProfileAsync(IUser user, Guid profileId, CancellationToken cancellationToken)
    {
        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        // Unassigned profiles are installation-wide settings resources: any Settings-authorized caller may manage.
        // Assigned profiles require Browse on every assigned site the caller mutates through — callers already gate
        // site-specific actions; here require Browse on all assigned roots when any exist.
        if (assignments.Count == 0)
            return;

        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (!await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                throw new BusinessProfileForbiddenException("Browse permission is required on every assigned website root.");
        }
    }

    private async Task<bool> CanSeeProfileAsync(
        IUser user,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        CancellationToken cancellationToken)
    {
        if (assignments.Count == 0)
            return true;

        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    private static string RequireDisplayName(string? displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName))
            throw new BusinessProfileValidationException("DisplayName is required.");
        string trimmed = displayName.Trim();
        if (trimmed.Length > 200)
            throw new BusinessProfileValidationException("DisplayName must be 200 characters or fewer.");
        return trimmed;
    }

    private static string NormalizeStatus(string? status)
    {
        string value = string.IsNullOrWhiteSpace(status) ? BusinessProfileStatus.Draft : status.Trim();
        if (!BusinessProfileStatus.All.Contains(value))
            throw new BusinessProfileValidationException($"Unsupported status '{value}'.");
        return value;
    }

    private static string RequireCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
            throw new BusinessProfileValidationException("Culture is required.");
        string trimmed = culture.Trim();
        if (trimmed.Length > 32)
            throw new BusinessProfileValidationException("Culture must be 32 characters or fewer.");
        if (trimmed.Length == 0)
            throw new BusinessProfileValidationException("Culture cannot be empty.");
        return trimmed;
    }

    private static void ValidateDocuments(BusinessDocument business, BrandDocument brand)
    {
        ArgumentNullException.ThrowIfNull(business);
        ArgumentNullException.ThrowIfNull(brand);
        string businessJson = BusinessProfileDocumentSerializer.SerializeBusiness(business);
        string brandJson = BusinessProfileDocumentSerializer.SerializeBrand(brand);
        if (businessJson.Length > ContentStudioPersistenceConstants.MaxBusinessDocumentLength)
            throw new BusinessProfileValidationException("Business document exceeds the maximum allowed size.");
        if (brandJson.Length > ContentStudioPersistenceConstants.MaxBusinessDocumentLength)
            throw new BusinessProfileValidationException("Brand document exceeds the maximum allowed size.");
        if (brand.Identity.LogoMediaKeys.Any(k => k == Guid.Empty))
            throw new BusinessProfileValidationException("Logo media keys must be non-empty Guids.");
    }

    private static (string Kind, Guid ContentKey, Guid SiteRootKey, string Culture, string? Label, string? Manual, string? SourceRevision)
        ValidateKnowledgeRequest(KnowledgeSourceWriteRequest request)
    {
        string kind = (request.SourceKind ?? string.Empty).Trim();
        if (!KnowledgeSourceKind.All.Contains(kind))
            throw new BusinessProfileValidationException($"Unsupported knowledge sourceKind '{kind}'.");

        if (request.SiteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        string culture = string.IsNullOrWhiteSpace(request.Culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : request.Culture.Trim();
        if (culture.Length > 32)
            throw new BusinessProfileValidationException("Culture must be 32 characters or fewer.");

        Guid contentKey = request.ContentKey ?? Guid.Empty;
        if (kind == KnowledgeSourceKind.Manual)
        {
            contentKey = Guid.Empty;
            if (string.IsNullOrWhiteSpace(request.ManualText))
                throw new BusinessProfileValidationException("Manual knowledge sources require manualText.");
        }
        else if (contentKey == Guid.Empty)
        {
            throw new BusinessProfileValidationException("contentKey is required for content-backed knowledge sources.");
        }

        string? manual = string.IsNullOrWhiteSpace(request.ManualText) ? null : request.ManualText.Trim();
        if (manual is { Length: > ContentStudioPersistenceConstants.MaxKnowledgeManualTextLength })
            throw new BusinessProfileValidationException("Manual text exceeds the maximum allowed size.");

        string? label = string.IsNullOrWhiteSpace(request.DisplayLabel) ? null : request.DisplayLabel.Trim();
        if (label is { Length: > 255 })
            throw new BusinessProfileValidationException("DisplayLabel must be 255 characters or fewer.");

        string? sourceRevision = string.IsNullOrWhiteSpace(request.SourceRevision) ? null : request.SourceRevision.Trim();
        if (sourceRevision is { Length: > 128 })
            throw new BusinessProfileValidationException("SourceRevision must be 128 characters or fewer.");

        return (kind, contentKey, request.SiteRootKey, culture, label, manual, sourceRevision);
    }

    private static BusinessAuditDto Audit(
        string action,
        string entityKind,
        Guid entityId,
        Guid profileId,
        Guid siteRootKey,
        Guid actorKey,
        DateTime occurredUtc,
        string? detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = occurredUtc,
            ActorKey = actorKey,
            Action = action,
            EntityKind = entityKind,
            EntityId = entityId,
            ProfileId = profileId,
            SiteRootKey = siteRootKey,
            Detail = detail is null
                ? null
                : detail.Length <= 1024 ? detail : detail[..1024],
        };

    private static BusinessProfileView ToView(
        BusinessProfileDto dto,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments) =>
        new()
        {
            Id = dto.Id,
            DisplayName = dto.DisplayName,
            Status = dto.Status,
            Business = BusinessProfileDocumentSerializer.DeserializeBusiness(dto.BusinessDocumentJson),
            Brand = BusinessProfileDocumentSerializer.DeserializeBrand(dto.BrandDocumentJson),
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
            Assignments = assignments.Select(ToAssignmentView).ToArray(),
        };

    private static BusinessSiteAssignmentView ToAssignmentView(BusinessSiteAssignmentDto dto) =>
        new()
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SiteRootKey = dto.SiteRootKey,
            Revision = dto.Revision,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };

    private static BusinessCultureOverrideView ToCultureView(
        BusinessCultureOverrideDto dto,
        BusinessDocument baselineBusiness,
        BrandDocument baselineBrand)
    {
        BusinessDocument? business = BusinessProfileDocumentSerializer.DeserializeOptionalBusiness(dto.BusinessDocumentJson);
        BrandDocument? brand = BusinessProfileDocumentSerializer.DeserializeOptionalBrand(dto.BrandDocumentJson);
        return new BusinessCultureOverrideView
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            Culture = dto.Culture,
            Business = business,
            Brand = brand,
            EffectiveBusiness = BusinessProfileDocumentMerge.MergeBusiness(baselineBusiness, business),
            EffectiveBrand = BusinessProfileDocumentMerge.MergeBrand(baselineBrand, brand),
            Revision = dto.Revision,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };
    }

    private static KnowledgeSourceView ToKnowledgeView(KnowledgeSourceDto dto) =>
        new()
        {
            Id = dto.Id,
            ProfileId = dto.ProfileId,
            SourceKind = dto.SourceKind,
            ContentKey = dto.ContentKey == Guid.Empty ? null : dto.ContentKey,
            SiteRootKey = dto.SiteRootKey,
            Culture = dto.Culture,
            DisplayLabel = dto.DisplayLabel,
            ManualText = dto.ManualText,
            SourceRevision = dto.SourceRevision,
            ExtractedUtc = dto.ExtractedUtc,
            Status = dto.Status,
            Revision = dto.Revision,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };
}
