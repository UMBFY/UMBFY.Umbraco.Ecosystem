using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public sealed class BusinessProfileService : IBusinessProfileService
{
    private readonly IBusinessProfileStore _store;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessBrandMediaValidator _brandMedia;
    private readonly IBusinessKnowledgeContentValidator _knowledgeContent;

    public BusinessProfileService(
        IBusinessProfileStore store,
        IContentStudioAccessService access,
        IBusinessWebsiteRootValidator websiteRoots,
        IBusinessCultureCatalog cultures,
        IBusinessBrandMediaValidator brandMedia,
        IBusinessKnowledgeContentValidator knowledgeContent)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _brandMedia = brandMedia ?? throw new ArgumentNullException(nameof(brandMedia));
        _knowledgeContent = knowledgeContent ?? throw new ArgumentNullException(nameof(knowledgeContent));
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
            views.Add(await ToViewAsync(profile, profileAssignments, user, cancellationToken).ConfigureAwait(false));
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

        return await ToViewAsync(profile, assignments, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessProfileView?> GetBySiteAsync(
        Guid siteRootKey,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        await _websiteRoots.EnsureWebsiteRootAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? assignment = await _store.GetAssignmentBySiteAsync(siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        if (assignment is null)
            return null;

        BusinessProfileDto? profile = await _store.GetProfileAsync(assignment.ProfileId, cancellationToken).ConfigureAwait(false);
        // Archived profiles are never resolved by site (assignments are cleared on archive; this is defensive).
        if (profile is null || string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            return null;

        // Caller can browse this site; still filter other sites / media in ToView.
        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(profile.Id, cancellationToken)
            .ConfigureAwait(false);
        if (!await CanSeeProfileAsync(user, assignments, cancellationToken).ConfigureAwait(false))
            return null;

        return await ToViewAsync(profile, assignments, user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessProfileView> CreateAsync(
        BusinessProfileCreateRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);
        EnsureSettingsManager(user);

        string displayName = RequireDisplayName(request.DisplayName);
        string status = NormalizeStatus(request.Status ?? BusinessProfileStatus.Draft);
        if (string.Equals(status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("New profiles cannot be created as Archived.");

        BusinessDocument business = request.Business ?? new BusinessDocument();
        BrandDocument brand = request.Brand ?? new BrandDocument();
        await ValidateDocumentsForWriteAsync(user, business, brand, cancellationToken).ConfigureAwait(false);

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

        // Unassigned: visible only to Settings managers.
        return await ToViewAsync(dto, [], user, cancellationToken).ConfigureAwait(false);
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

        if (string.Equals(existing.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Archived profiles cannot be updated or reactivated; create a new profile instead.");

        string displayName = RequireDisplayName(request.DisplayName);
        string status = NormalizeStatus(request.Status);
        if (string.Equals(status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Use the archive action to archive a profile.");

        BusinessDocument business = request.Business
            ?? BusinessProfileDocumentSerializer.DeserializeBusiness(existing.BusinessDocumentJson);
        BrandDocument brand = BusinessProfileDocumentSerializer.DeserializeBrand(existing.BrandDocumentJson);
        await ValidateDocumentsForWriteAsync(user, business, brand, cancellationToken).ConfigureAwait(false);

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
        return await ToViewAsync(existing, assignments, user, cancellationToken).ConfigureAwait(false);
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
        if (string.Equals(existing.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Archived profiles cannot be updated.");

        BrandDocument brand = request.Brand ?? throw new BusinessProfileValidationException("Brand document is required.");
        BusinessDocument business = BusinessProfileDocumentSerializer.DeserializeBusiness(existing.BusinessDocumentJson);
        await ValidateDocumentsForWriteAsync(user, business, brand, cancellationToken).ConfigureAwait(false);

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
        return await ToViewAsync(existing, assignments, user, cancellationToken).ConfigureAwait(false);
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

        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(id, cancellationToken)
            .ConfigureAwait(false);
        // Clearing assignments requires Browse on each assigned site (or Settings with Browse on each).
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (!await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                throw new BusinessProfileForbiddenException(
                    "Browse permission is required on every assigned website root before archiving.");
        }

        existing.Status = BusinessProfileStatus.Archived;
        existing.Revision = expectedRevision + 1;
        existing.UpdatedUtc = DateTime.UtcNow;
        existing.UpdatedBy = user.Key;

        DateTime now = existing.UpdatedUtc;
        var assignmentAudits = assignments.Select(a => Audit(
            BusinessAuditAction.AssignmentClear,
            BusinessAuditEntityKind.Assignment,
            a.Id,
            id,
            a.SiteRootKey,
            user.Key,
            now,
            "cleared-on-archive")).ToArray();

        try
        {
            bool updated = await _store.ArchiveProfileClearingAssignmentsAsync(
                existing,
                expectedRevision,
                assignments,
                Audit(
                    BusinessAuditAction.ProfileArchive,
                    BusinessAuditEntityKind.Profile,
                    existing.Id,
                    existing.Id,
                    Guid.Empty,
                    user.Key,
                    now,
                    existing.DisplayName),
                assignmentAudits,
                cancellationToken).ConfigureAwait(false);
            if (!updated)
                throw new BusinessProfileConcurrencyException("The business profile was changed by another user.");
        }
        catch (InvalidOperationException)
        {
            throw new BusinessProfileConcurrencyException("A website assignment was changed while archiving.");
        }

        return await ToViewAsync(existing, [], user, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BusinessSiteAssignmentView> AssignSiteAsync(
        Guid profileId,
        BusinessSiteAssignmentRequest request,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        BusinessProfileDto profile = await RequireProfileAsync(profileId, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(profile.Status, BusinessProfileStatus.Active, StringComparison.Ordinal)
            && !string.Equals(profile.Status, BusinessProfileStatus.Draft, StringComparison.Ordinal))
        {
            throw new BusinessProfileValidationException("Only Draft or Active profiles can be assigned to websites.");
        }

        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Archived profiles cannot be assigned to websites.");

        // Prevent assigning an inaccessible profile onto a site the caller controls.
        await EnsureCanManageProfileAsync(user, profileId, cancellationToken).ConfigureAwait(false);
        await _websiteRoots.EnsureWebsiteRootAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the website root.");

        BusinessSiteAssignmentDto? existing = await _store.GetAssignmentBySiteAsync(request.SiteRootKey, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            if (request.ExpectedExistingAssignmentRevision is null)
            {
                throw new BusinessProfileValidationException(
                    "ExpectedExistingAssignmentRevision is required when replacing an existing website assignment.");
            }

            // Replacing another profile's assignment also requires manage rights on that profile.
            if (existing.ProfileId != profileId)
                await EnsureCanManageProfileAsync(user, existing.ProfileId, cancellationToken).ConfigureAwait(false);
        }

        DateTime now = DateTime.UtcNow;
        BusinessSiteAssignmentDto dto;
        if (existing is null)
        {
            dto = new BusinessSiteAssignmentDto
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
        }
        else
        {
            // Preserve assignment id and bump revision atomically (stable concurrency identity).
            dto = new BusinessSiteAssignmentDto
            {
                Id = existing.Id,
                ProfileId = profileId,
                SiteRootKey = request.SiteRootKey,
                Revision = request.ExpectedExistingAssignmentRevision!.Value + 1,
                CreatedUtc = existing.CreatedUtc,
                CreatedBy = existing.CreatedBy,
                UpdatedUtc = now,
                UpdatedBy = user.Key,
            };
        }

        try
        {
            await _store.UpsertAssignmentAsync(
                dto,
                existing,
                request.ExpectedExistingAssignmentRevision,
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
        catch (InvalidOperationException ex) when (ex.Message.Contains("not assignable", StringComparison.Ordinal))
        {
            throw new BusinessProfileValidationException("Archived profiles cannot be assigned to websites.");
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
        BusinessSiteAssignmentDto assignment = await _store.GetAssignmentAsync(assignmentId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new BusinessProfileNotFoundException("Website assignment was not found.");

        await EnsureCanManageProfileAsync(user, assignment.ProfileId, cancellationToken).ConfigureAwait(false);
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
        BrandDocument baselineBrand = await FilterBrandForReadAsync(
            user,
            BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson),
            cancellationToken).ConfigureAwait(false);
        IReadOnlyList<BusinessCultureOverrideDto> rows = await _store.ListCultureOverridesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);

        var views = new List<BusinessCultureOverrideView>(rows.Count);
        foreach (BusinessCultureOverrideDto row in rows)
        {
            if (!await CanAccessCultureQuietAsync(user, row.Culture, cancellationToken).ConfigureAwait(false))
                continue;
            views.Add(await ToCultureViewAsync(row, baselineBusiness, baselineBrand, user, cancellationToken)
                .ConfigureAwait(false));
        }

        return views;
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
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            throw new BusinessProfileValidationException("Archived profiles cannot receive culture overrides.");

        string culture = await _cultures.NormalizeConfiguredCultureAsync(request.Culture, cancellationToken)
            .ConfigureAwait(false);
        await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        if (request.Business is null && request.Brand is null)
            throw new BusinessProfileValidationException("At least one of business or brand override documents is required.");

        if (request.Business is not null)
            await ValidateDocumentsForWriteAsync(user, request.Business, new BrandDocument(), cancellationToken)
                .ConfigureAwait(false);
        if (request.Brand is not null)
            await ValidateDocumentsForWriteAsync(user, new BusinessDocument(), request.Brand, cancellationToken)
                .ConfigureAwait(false);

        BusinessCultureOverrideDto? existing = await _store.GetCultureOverrideAsync(profileId, culture, cancellationToken)
            .ConfigureAwait(false);
        DateTime now = DateTime.UtcNow;
        string? businessJson = request.Business is null
            ? existing?.BusinessDocumentJson
            : BusinessProfileDocumentSerializer.SerializeBusiness(request.Business);
        string? brandJson = request.Brand is null
            ? existing?.BrandDocumentJson
            : BusinessProfileDocumentSerializer.SerializeBrand(request.Brand);

        BusinessDocument baselineBusiness = BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson);
        BrandDocument baselineBrand = BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson);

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
            return await ToCultureViewAsync(created, baselineBusiness, baselineBrand, user, cancellationToken)
                .ConfigureAwait(false);
        }

        int expected = request.ExpectedRevision
            ?? throw new BusinessProfileValidationException("ExpectedRevision is required when updating a culture override.");
        existing.Culture = culture;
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

        return await ToCultureViewAsync(existing, baselineBusiness, baselineBrand, user, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeleteCultureOverrideAsync(
        Guid overrideId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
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

        await _cultures.EnsureUserMayAccessCultureAsync(user, found.Culture, cancellationToken).ConfigureAwait(false);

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

        string normalized = await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
        await _cultures.EnsureUserMayAccessCultureAsync(user, normalized, cancellationToken).ConfigureAwait(false);
        BusinessCultureOverrideDto? overlay = await _store.GetCultureOverrideAsync(profileId, normalized, cancellationToken)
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
        BrandDocument baseline = await FilterBrandForReadAsync(
            user,
            BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson),
            cancellationToken).ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(culture))
            return baseline;

        string normalized = await _cultures.NormalizeConfiguredCultureAsync(culture, cancellationToken).ConfigureAwait(false);
        await _cultures.EnsureUserMayAccessCultureAsync(user, normalized, cancellationToken).ConfigureAwait(false);
        BusinessCultureOverrideDto? overlay = await _store.GetCultureOverrideAsync(profileId, normalized, cancellationToken)
            .ConfigureAwait(false);
        BrandDocument? overlayBrand = BusinessProfileDocumentSerializer.DeserializeOptionalBrand(overlay?.BrandDocumentJson);
        if (overlayBrand is not null)
            overlayBrand = await FilterBrandForReadAsync(user, overlayBrand, cancellationToken).ConfigureAwait(false);
        return BusinessProfileDocumentMerge.MergeBrand(baseline, overlayBrand);
    }

    public async Task<IReadOnlyList<KnowledgeSourceView>> ListKnowledgeSourcesAsync(
        Guid profileId,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        await RequireVisibleProfileAsync(profileId, user, cancellationToken).ConfigureAwait(false);
        EnsureSettingsManager(user);
        IReadOnlyList<KnowledgeSourceDto> rows = await _store.ListKnowledgeSourcesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        var visible = new List<KnowledgeSourceView>(rows.Count);
        foreach (KnowledgeSourceDto row in rows)
        {
            if (!await _access.CanBrowseAsync(user, row.SiteRootKey, cancellationToken).ConfigureAwait(false))
                continue;
            if (!await CanAccessCultureQuietAsync(user, row.Culture, cancellationToken).ConfigureAwait(false))
                continue;
            visible.Add(await ToKnowledgeViewForReadAsync(user, row, cancellationToken).ConfigureAwait(false));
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
            await ValidateKnowledgeRequestAsync(user, request, cancellationToken).ConfigureAwait(false);

        await EnsurePageIsNewSourceAsync(profileId, null, kind, contentKey, culture, cancellationToken).ConfigureAwait(false);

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

        // Original scope must remain browsable before any modification (prevents cross-site privilege escalation).
        await _websiteRoots.EnsureWebsiteRootAsync(existing.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, existing.SiteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new BusinessProfileForbiddenException(
                "Browse permission is required on the existing knowledge source website root.");
        }

        await _cultures.EnsureUserMayAccessCultureAsync(user, existing.Culture, cancellationToken).ConfigureAwait(false);

        (string kind, Guid contentKey, Guid siteRootKey, string culture, string? label, string? manual, string? sourceRevision) =
            await ValidateKnowledgeRequestAsync(user, request, cancellationToken).ConfigureAwait(false);

        int expected = request.ExpectedRevision
            ?? throw new BusinessProfileValidationException("ExpectedRevision is required when updating a knowledge source.");

        await EnsurePageIsNewSourceAsync(existing.ProfileId, sourceId, kind, contentKey, culture, cancellationToken)
            .ConfigureAwait(false);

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
        await _websiteRoots.EnsureWebsiteRootAsync(existing.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, existing.SiteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge source website root.");
        await _cultures.EnsureUserMayAccessCultureAsync(user, existing.Culture, cancellationToken).ConfigureAwait(false);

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
        EnsureSettingsManager(user);
        IReadOnlyList<BusinessSiteAssignmentDto> assignments = await _store.ListAssignmentsAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        // Unassigned profiles: Settings managers may manage them.
        // Assigned / shared profiles: Browse is required on every assigned website root so a Site-A editor cannot
        // manage (or reassign) a Site-B-only profile.
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (!await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                throw new BusinessProfileForbiddenException("Browse permission is required on every assigned website root.");
        }
    }

    private void EnsureSettingsManager(IUser user)
    {
        if (!_access.HasSettingsSection(user))
            throw new BusinessProfileForbiddenException("Settings section access is required to manage business profiles.");
    }

    private async Task<bool> CanSeeProfileAsync(
        IUser user,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        CancellationToken cancellationToken)
    {
        // Unassigned profiles are Settings-only — ordinary content editors must not discover them.
        if (assignments.Count == 0)
            return _access.HasSettingsSection(user);

        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                return true;
        }

        return false;
    }

    private async Task<IReadOnlyList<BusinessSiteAssignmentDto>> FilterVisibleAssignmentsAsync(
        IUser user,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        CancellationToken cancellationToken)
    {
        var visible = new List<BusinessSiteAssignmentDto>(assignments.Count);
        foreach (BusinessSiteAssignmentDto assignment in assignments)
        {
            if (await _access.CanBrowseAsync(user, assignment.SiteRootKey, cancellationToken).ConfigureAwait(false))
                visible.Add(assignment);
        }

        return visible;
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
        // Migrate legacy "Approved" naming from early M3.9.1 drafts.
        if (string.Equals(value, "Approved", StringComparison.OrdinalIgnoreCase))
            value = BusinessProfileStatus.Active;
        if (!BusinessProfileStatus.All.Contains(value))
            throw new BusinessProfileValidationException($"Unsupported status '{value}'.");
        return value;
    }

    private async Task ValidateDocumentsForWriteAsync(
        IUser user,
        BusinessDocument business,
        BrandDocument brand,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(business);
        ArgumentNullException.ThrowIfNull(brand);
        string businessJson = BusinessProfileDocumentSerializer.SerializeBusiness(business);
        string brandJson = BusinessProfileDocumentSerializer.SerializeBrand(brand);
        if (businessJson.Length > ContentStudioPersistenceConstants.MaxBusinessDocumentLength)
            throw new BusinessProfileValidationException("Business document exceeds the maximum allowed size.");
        if (brandJson.Length > ContentStudioPersistenceConstants.MaxBusinessDocumentLength)
            throw new BusinessProfileValidationException("Brand document exceeds the maximum allowed size.");
        await _brandMedia.EnsureWritableLogoMediaAsync(user, brand.Identity.LogoMediaKeys, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task EnsurePageIsNewSourceAsync(
        Guid profileId,
        Guid? exceptId,
        string kind,
        Guid contentKey,
        string culture,
        CancellationToken cancellationToken)
    {
        if (kind == KnowledgeSourceKind.Manual)
            return;

        IReadOnlyList<KnowledgeSourceDto> sources = await _store.ListKnowledgeSourcesAsync(profileId, cancellationToken)
            .ConfigureAwait(false);
        if (sources.Any(s => s.Id != exceptId
                && s.SourceKind == kind
                && s.ContentKey == contentKey
                && string.Equals(s.Culture, culture, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessProfileValidationException("This page is already in the list for this language.");
        }
    }

    private async Task<(string Kind, Guid ContentKey, Guid SiteRootKey, string Culture, string? Label, string? Manual, string? SourceRevision)>
        ValidateKnowledgeRequestAsync(IUser user, KnowledgeSourceWriteRequest request, CancellationToken cancellationToken)
    {
        string kind = (request.SourceKind ?? string.Empty).Trim();
        if (!KnowledgeSourceKind.All.Contains(kind))
            throw new BusinessProfileValidationException($"Unsupported knowledge sourceKind '{kind}'.");

        if (request.SiteRootKey == Guid.Empty)
            throw new BusinessProfileValidationException("siteRootKey is required.");

        Guid siteRootKey = request.SiteRootKey;
        await _websiteRoots.EnsureWebsiteRootAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            throw new BusinessProfileForbiddenException("Browse permission is required on the knowledge source website root.");

        string culture;
        if (string.IsNullOrWhiteSpace(request.Culture))
            culture = ContentStudioPersistenceConstants.AllCulturesSentinel;
        else
            culture = await _cultures.NormalizeConfiguredCultureAsync(request.Culture, cancellationToken).ConfigureAwait(false);

        await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        await _cultures.EnsureCultureAllowedForSiteAsync(siteRootKey, culture, cancellationToken).ConfigureAwait(false);

        Guid contentKey = request.ContentKey ?? Guid.Empty;
        if (kind == KnowledgeSourceKind.Manual)
        {
            contentKey = Guid.Empty;
            if (string.IsNullOrWhiteSpace(request.ManualText))
                throw new BusinessProfileValidationException("Manual knowledge sources require manualText.");
        }
        else
        {
            if (contentKey == Guid.Empty)
                throw new BusinessProfileValidationException("contentKey is required for content-backed knowledge sources.");

            await _knowledgeContent.EnsureContentScopedToSiteAsync(
                    user,
                    contentKey,
                    siteRootKey,
                    culture,
                    cancellationToken)
                .ConfigureAwait(false);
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

        return (kind, contentKey, siteRootKey, culture, label, manual, sourceRevision);
    }

    private async Task<bool> CanAccessCultureQuietAsync(IUser user, string culture, CancellationToken cancellationToken)
    {
        try
        {
            await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (BusinessProfileForbiddenException)
        {
            return false;
        }
        catch (BusinessProfileValidationException)
        {
            return false;
        }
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

    private async Task<BusinessProfileView> ToViewAsync(
        BusinessProfileDto dto,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        IUser user,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<BusinessSiteAssignmentDto> visibleAssignments =
            await FilterVisibleAssignmentsAsync(user, assignments, cancellationToken).ConfigureAwait(false);
        BrandDocument brand = await FilterBrandForReadAsync(
            user,
            BusinessProfileDocumentSerializer.DeserializeBrand(dto.BrandDocumentJson),
            cancellationToken).ConfigureAwait(false);

        return new BusinessProfileView
        {
            Id = dto.Id,
            DisplayName = dto.DisplayName,
            Status = dto.Status,
            Business = BusinessProfileDocumentSerializer.DeserializeBusiness(dto.BusinessDocumentJson),
            Brand = brand,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
            Assignments = visibleAssignments.Select(ToAssignmentView).ToArray(),
        };
    }

    private async Task<BrandDocument> FilterBrandForReadAsync(
        IUser user,
        BrandDocument brand,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> logos = await _brandMedia.FilterReadableLogoMediaAsync(
            user,
            brand.Identity.LogoMediaKeys,
            cancellationToken).ConfigureAwait(false);
        brand.Identity.LogoMediaKeys = [.. logos];
        return brand;
    }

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

    private async Task<BusinessCultureOverrideView> ToCultureViewAsync(
        BusinessCultureOverrideDto dto,
        BusinessDocument baselineBusiness,
        BrandDocument baselineBrand,
        IUser user,
        CancellationToken cancellationToken)
    {
        BusinessDocument? business = BusinessProfileDocumentSerializer.DeserializeOptionalBusiness(dto.BusinessDocumentJson);
        BrandDocument? brand = BusinessProfileDocumentSerializer.DeserializeOptionalBrand(dto.BrandDocumentJson);
        if (brand is not null)
            brand = await FilterBrandForReadAsync(user, brand, cancellationToken).ConfigureAwait(false);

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
            ContentFingerprint = dto.ContentFingerprint,
            LastError = dto.LastError,
            ItemCount = dto.ItemCount,
            Status = dto.Status,
            Revision = dto.Revision,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
            ContentAccessible = true,
        };

    /// <summary>
    /// Revalidates content-backed sources before exposing restricted details (PR #411 / M3.9.2).
    /// Moved, deleted or inaccessible content yields a redacted row managers can still remove.
    /// </summary>
    private async Task<KnowledgeSourceView> ToKnowledgeViewForReadAsync(
        IUser user,
        KnowledgeSourceDto dto,
        CancellationToken cancellationToken)
    {
        KnowledgeSourceView view = ToKnowledgeView(dto);
        if (dto.ContentKey == Guid.Empty)
            return view;

        try
        {
            await _knowledgeContent.EnsureContentScopedToSiteAsync(
                    user,
                    dto.ContentKey,
                    dto.SiteRootKey,
                    dto.Culture,
                    cancellationToken)
                .ConfigureAwait(false);
            return view;
        }
        catch (BusinessProfileValidationException)
        {
            return RedactKnowledgeDetails(view);
        }
        catch (BusinessProfileForbiddenException)
        {
            return RedactKnowledgeDetails(view);
        }
    }

    private static KnowledgeSourceView RedactKnowledgeDetails(KnowledgeSourceView view) =>
        new()
        {
            Id = view.Id,
            ProfileId = view.ProfileId,
            SourceKind = view.SourceKind,
            ContentKey = null,
            SiteRootKey = view.SiteRootKey,
            Culture = view.Culture,
            DisplayLabel = "(content inaccessible)",
            ManualText = null,
            SourceRevision = null,
            ExtractedUtc = view.ExtractedUtc,
            ContentFingerprint = null,
            LastError = null,
            ItemCount = view.ItemCount,
            Status = view.Status,
            Revision = view.Revision,
            UpdatedUtc = view.UpdatedUtc,
            UpdatedBy = view.UpdatedBy,
            ContentAccessible = false,
        };
}
