using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessProfileServiceTests
{
    private static readonly Guid Actor = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SiteA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SiteB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid NestedPage = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid LogoOk = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid LogoDenied = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid LogoMissing = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");

    [Fact]
    public async Task CreateUpdateAndArchive_UsesOptimisticConcurrency_AndClearsAssignments()
    {
        (BusinessProfileService service, InMemoryBusinessProfileStore store, FakeAccessService access, _, _, _, _) = Create();
        IUser manager = Manager();

        BusinessProfileView created = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Acme Agency",
                Status = BusinessProfileStatus.Active,
                Business = new BusinessDocument { Company = { CompanyName = "Acme" } },
                Brand = new BrandDocument { Identity = { BrandName = "Acme", LogoMediaKeys = [LogoOk] } },
            },
            manager);

        Assert.Equal(1, created.Revision);
        Assert.Equal(BusinessProfileStatus.Active, created.Status);
        Assert.Equal([LogoOk], created.Brand.Identity.LogoMediaKeys);

        await service.AssignSiteAsync(
            created.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
            manager);

        BusinessProfileView archived = await service.ArchiveAsync(created.Id, created.Revision, manager);
        Assert.Equal(BusinessProfileStatus.Archived, archived.Status);
        Assert.Empty(archived.Assignments);
        Assert.Empty(await store.ListAssignmentsAsync(created.Id));
        Assert.Null(await service.GetBySiteAsync(SiteA, manager));

        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.UpdateAsync(
                created.Id,
                new BusinessProfileUpdateRequest
                {
                    DisplayName = "Acme Agency",
                    Status = BusinessProfileStatus.Active,
                    ExpectedRevision = archived.Revision,
                },
                manager));

        _ = access;
    }

    [Fact]
    public async Task AssignSite_RejectsInaccessibleProfile_InvalidRoot_AndStaleRevision()
    {
        (BusinessProfileService service, _, FakeAccessService access, FakeWebsiteRootValidator roots, _, _, _) = Create();
        IUser manager = Manager();

        BusinessProfileView siteBOnly = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Site B Profile", Status = BusinessProfileStatus.Active },
            manager);
        await service.AssignSiteAsync(
            siteBOnly.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteB },
            manager);

        // Caller loses Browse on Site B — cannot assign that profile onto Site A.
        access.DeniedSites.Add(SiteB);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.AssignSiteAsync(
                siteBOnly.Id,
                new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
                manager));

        access.DeniedSites.Clear();
        roots.InvalidRoots.Add(NestedPage);
        BusinessProfileView draft = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Draft Root Check", Status = BusinessProfileStatus.Draft },
            manager);
        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.AssignSiteAsync(
                draft.Id,
                new BusinessSiteAssignmentRequest { SiteRootKey = NestedPage },
                manager));

        BusinessProfileView first = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "First", Status = BusinessProfileStatus.Active },
            manager);
        BusinessProfileView second = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Second", Status = BusinessProfileStatus.Active },
            manager);
        BusinessSiteAssignmentView existing = await service.AssignSiteAsync(
            first.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
            manager);

        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.AssignSiteAsync(
                second.Id,
                new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
                manager));

        await Assert.ThrowsAsync<BusinessProfileConcurrencyException>(() =>
            service.AssignSiteAsync(
                second.Id,
                new BusinessSiteAssignmentRequest
                {
                    SiteRootKey = SiteA,
                    ExpectedExistingAssignmentRevision = existing.Revision + 5,
                },
                manager));

        BusinessSiteAssignmentView replaced = await service.AssignSiteAsync(
            second.Id,
            new BusinessSiteAssignmentRequest
            {
                SiteRootKey = SiteA,
                ExpectedExistingAssignmentRevision = existing.Revision,
            },
            manager);
        Assert.Equal(second.Id, replaced.ProfileId);
        Assert.Equal(existing.Id, replaced.Id);
        Assert.Equal(existing.Revision + 1, replaced.Revision);
    }

    [Fact]
    public async Task AssignSite_AfterArchive_FailsClosed_AndCannotLeaveArchivedAssigned()
    {
        (BusinessProfileService service, InMemoryBusinessProfileStore store, _, _, _, _, _) = Create();
        IUser manager = Manager();

        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Race Profile", Status = BusinessProfileStatus.Active },
            manager);
        await service.AssignSiteAsync(profile.Id, new BusinessSiteAssignmentRequest { SiteRootKey = SiteA }, manager);

        BusinessProfileView archived = await service.ArchiveAsync(profile.Id, profile.Revision, manager);
        Assert.Empty(await store.ListAssignmentsAsync(profile.Id));

        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.AssignSiteAsync(
                archived.Id,
                new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
                manager));
        Assert.Empty(await store.ListAssignmentsAsync(profile.Id));
    }

    [Fact]
    public async Task Visibility_HidesUnassignedFromContentEditors_AndFiltersCrossSiteAssignments()
    {
        (BusinessProfileService service, _, FakeAccessService access, _, _, FakeBrandMediaValidator media, _) = Create();
        IUser manager = Manager();
        media.Existing.Add(LogoOk);
        media.Existing.Add(LogoDenied);

        BusinessProfileView unassigned = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Unassigned",
                Brand = new BrandDocument { Identity = { LogoMediaKeys = [LogoOk, LogoDenied] } },
            },
            manager);

        access.SettingsSection = false;
        IUser editor = Editor();
        Assert.Empty(await service.ListAsync(editor));
        Assert.Null(await service.GetAsync(unassigned.Id, editor));

        access.SettingsSection = true;
        BusinessProfileView shared = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Shared",
                Status = BusinessProfileStatus.Active,
                Brand = new BrandDocument { Identity = { LogoMediaKeys = [LogoOk, LogoDenied] } },
            },
            manager);
        await service.AssignSiteAsync(shared.Id, new BusinessSiteAssignmentRequest { SiteRootKey = SiteA }, manager);
        await service.AssignSiteAsync(shared.Id, new BusinessSiteAssignmentRequest { SiteRootKey = SiteB }, manager);

        access.SettingsSection = false;
        access.DeniedSites.Add(SiteB);
        media.Denied.Add(LogoDenied);

        BusinessProfileView? visible = await service.GetAsync(shared.Id, editor);
        Assert.NotNull(visible);
        Assert.Single(visible.Assignments);
        Assert.Equal(SiteA, visible.Assignments[0].SiteRootKey);
        Assert.Equal([LogoOk], visible.Brand.Identity.LogoMediaKeys);
        Assert.DoesNotContain(visible.Assignments, a => a.SiteRootKey == SiteB);
    }

    [Fact]
    public async Task ContentEditor_CannotManage_WithoutSettings()
    {
        (BusinessProfileService service, _, FakeAccessService access, _, _, _, _) = Create();
        access.SettingsSection = false;
        IUser editor = Editor();

        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.CreateAsync(new BusinessProfileCreateRequest { DisplayName = "Nope" }, editor));
    }

    [Fact]
    public async Task CultureOverride_NormalizesCase_AndInheritsMissingFields()
    {
        (BusinessProfileService service, _, _, _, _, _, _) = Create();
        IUser manager = Manager();

        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Localized Co",
                Status = BusinessProfileStatus.Active,
                Business = new BusinessDocument
                {
                    Company =
                    {
                        CompanyName = "Localized Co",
                        Description = "Baseline description",
                        Mission = "Baseline mission",
                    },
                },
                Brand = new BrandDocument { Voice = { ToneOfVoice = "Professional" } },
            },
            manager);

        BusinessCultureOverrideView culture = await service.UpsertCultureOverrideAsync(
            profile.Id,
            new BusinessCultureOverrideWriteRequest
            {
                Culture = "da-dk",
                Business = new BusinessDocument { Company = { Description = "Dansk beskrivelse" } },
            },
            manager);

        Assert.Equal("da-DK", culture.Culture);
        Assert.Equal("Dansk beskrivelse", culture.EffectiveBusiness.Company.Description);
        Assert.Equal("Localized Co", culture.EffectiveBusiness.Company.CompanyName);
        Assert.Equal("Baseline mission", culture.EffectiveBusiness.Company.Mission);

        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.UpsertCultureOverrideAsync(
                profile.Id,
                new BusinessCultureOverrideWriteRequest
                {
                    Culture = "sv-SE",
                    Business = new BusinessDocument { Company = { Description = "x" } },
                },
                manager));
    }

    [Fact]
    public async Task BrandMedia_RejectsMissingAndInaccessible_OnWrite()
    {
        (BusinessProfileService service, _, _, _, _, FakeBrandMediaValidator media, _) = Create();
        IUser manager = Manager();
        media.Existing.Add(LogoOk);

        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.CreateAsync(
                new BusinessProfileCreateRequest
                {
                    DisplayName = "Missing logo",
                    Brand = new BrandDocument { Identity = { LogoMediaKeys = [LogoMissing] } },
                },
                manager));

        media.Existing.Add(LogoDenied);
        media.Denied.Add(LogoDenied);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.CreateAsync(
                new BusinessProfileCreateRequest
                {
                    DisplayName = "Denied logo",
                    Brand = new BrandDocument { Identity = { LogoMediaKeys = [LogoDenied] } },
                },
                manager));
    }

    [Fact]
    public async Task KnowledgeSource_RequiresBrowse_ContentScope_AndCultureAuth()
    {
        (BusinessProfileService service, _, FakeAccessService access, _, FakeCultureCatalog cultures, _, FakeKnowledgeContentValidator knowledge) =
            Create();
        IUser manager = Manager();
        Guid contentOnA = Guid.Parse("12345678-1234-1234-1234-1234567890ab");
        Guid contentOnB = Guid.Parse("22345678-1234-1234-1234-1234567890ab");
        knowledge.Existing.Add(contentOnA);
        knowledge.Existing.Add(contentOnB);
        knowledge.ContentToSiteRoot[contentOnA] = SiteA;
        knowledge.ContentToSiteRoot[contentOnB] = SiteB;

        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Knowledge Co", Status = BusinessProfileStatus.Active },
            manager);

        KnowledgeSourceView registered = await service.RegisterKnowledgeSourceAsync(
            profile.Id,
            new KnowledgeSourceWriteRequest
            {
                SourceKind = KnowledgeSourceKind.Manual,
                SiteRootKey = SiteA,
                ManualText = "We build Umbraco sites for agencies.",
            },
            manager);
        Assert.Null(registered.ExtractedUtc);

        access.DeniedSites.Add(SiteA);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.RegisterKnowledgeSourceAsync(
                profile.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteA,
                    ContentKey = contentOnA,
                    Culture = "en-US",
                },
                manager));

        access.DeniedSites.Clear();
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.RegisterKnowledgeSourceAsync(
                profile.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteA,
                    ContentKey = contentOnB,
                    Culture = "en-US",
                },
                manager));

        KnowledgeSourceView contentSource = await service.RegisterKnowledgeSourceAsync(
            profile.Id,
            new KnowledgeSourceWriteRequest
            {
                SourceKind = KnowledgeSourceKind.ContentNode,
                SiteRootKey = SiteA,
                ContentKey = contentOnA,
                Culture = "en-US",
            },
            manager);

        // The same page and language once more is said in words, not by a database error.
        await Assert.ThrowsAsync<BusinessProfileValidationException>(() =>
            service.RegisterKnowledgeSourceAsync(
                profile.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteA,
                    ContentKey = contentOnA,
                    Culture = "en-US",
                },
                manager));

        // Update requires Browse on the original site even when moving destination.
        access.DeniedSites.Add(SiteA);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.UpdateKnowledgeSourceAsync(
                contentSource.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteB,
                    ContentKey = contentOnB,
                    Culture = "en-US",
                    ExpectedRevision = contentSource.Revision,
                },
                manager));

        access.DeniedSites.Clear();
        cultures.DeniedCultures.Add("da-DK");
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.UpdateKnowledgeSourceAsync(
                contentSource.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteA,
                    ContentKey = contentOnA,
                    Culture = "da-DK",
                    ExpectedRevision = contentSource.Revision,
                },
                manager));
    }

    [Fact]
    public async Task ListKnowledgeSources_RedactsInaccessibleContentDetails()
    {
        (BusinessProfileService service, _, _, _, _, _, FakeKnowledgeContentValidator knowledge) = Create();
        IUser manager = Manager();
        Guid contentOnA = Guid.Parse("32345678-1234-1234-1234-1234567890ab");
        knowledge.Existing.Add(contentOnA);
        knowledge.ContentToSiteRoot[contentOnA] = SiteA;

        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Redact Co", Status = BusinessProfileStatus.Active },
            manager);

        KnowledgeSourceView contentSource = await service.RegisterKnowledgeSourceAsync(
            profile.Id,
            new KnowledgeSourceWriteRequest
            {
                SourceKind = KnowledgeSourceKind.ContentNode,
                SiteRootKey = SiteA,
                ContentKey = contentOnA,
                Culture = "en-US",
                DisplayLabel = "Homepage copy",
            },
            manager);

        IReadOnlyList<KnowledgeSourceView> before = await service.ListKnowledgeSourcesAsync(profile.Id, manager);
        Assert.Contains(before, s => s.Id == contentSource.Id && s.ContentAccessible && s.ContentKey == contentOnA);

        knowledge.Existing.Remove(contentOnA);
        IReadOnlyList<KnowledgeSourceView> afterDelete = await service.ListKnowledgeSourcesAsync(profile.Id, manager);
        KnowledgeSourceView redacted = Assert.Single(afterDelete, s => s.Id == contentSource.Id);
        Assert.False(redacted.ContentAccessible);
        Assert.Null(redacted.ContentKey);
        Assert.Null(redacted.ManualText);
        Assert.Equal("(content inaccessible)", redacted.DisplayLabel);

        knowledge.Existing.Add(contentOnA);
        knowledge.DeniedBrowse.Add(contentOnA);
        IReadOnlyList<KnowledgeSourceView> afterDeny = await service.ListKnowledgeSourcesAsync(profile.Id, manager);
        KnowledgeSourceView denied = Assert.Single(afterDeny, s => s.Id == contentSource.Id);
        Assert.False(denied.ContentAccessible);
        Assert.Null(denied.ContentKey);
        Assert.Equal("(content inaccessible)", denied.DisplayLabel);
    }

    [Fact]
    public async Task CultureOperations_EnforceUserLanguagePermissions()
    {
        (BusinessProfileService service, _, _, _, FakeCultureCatalog cultures, _, _) = Create();
        IUser manager = Manager();
        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Locale Co", Status = BusinessProfileStatus.Active },
            manager);

        BusinessCultureOverrideView en = await service.UpsertCultureOverrideAsync(
            profile.Id,
            new BusinessCultureOverrideWriteRequest
            {
                Culture = "en-US",
                Business = new BusinessDocument { Company = { CompanyName = "EN" } },
            },
            manager);

        cultures.DeniedCultures.Add("da-DK");
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.UpsertCultureOverrideAsync(
                profile.Id,
                new BusinessCultureOverrideWriteRequest
                {
                    Culture = "da-DK",
                    Business = new BusinessDocument { Company = { CompanyName = "DA" } },
                },
                manager));

        cultures.DeniedCultures.Clear();
        BusinessCultureOverrideView da = await service.UpsertCultureOverrideAsync(
            profile.Id,
            new BusinessCultureOverrideWriteRequest
            {
                Culture = "da-DK",
                Business = new BusinessDocument { Company = { CompanyName = "DA" } },
            },
            manager);

        cultures.DeniedCultures.Add("da-DK");
        IReadOnlyList<BusinessCultureOverrideView> listed = await service.ListCultureOverridesAsync(profile.Id, manager);
        Assert.Single(listed);
        Assert.Equal("en-US", listed[0].Culture);

        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.GetEffectiveBusinessAsync(profile.Id, "da-DK", manager));
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.DeleteCultureOverrideAsync(da.Id, da.Revision, manager));

        cultures.DeniedCultures.Clear();
        await service.DeleteCultureOverrideAsync(en.Id, en.Revision, manager);
    }

    [Fact]
    public void DocumentSerializer_RejectsUnknownSchemaVersion()
    {
        Assert.Throws<BusinessProfileValidationException>(() =>
            BusinessProfileDocumentSerializer.DeserializeBusiness("""{"schemaVersion":"nope"}"""));
        Assert.Throws<BusinessProfileValidationException>(() =>
            BusinessProfileDocumentSerializer.DeserializeBrand("""{"schemaVersion":"nope"}"""));
    }

    [Fact]
    public void ActiveStatus_IsEligibleForAiContext_ArchivedIsNot()
    {
        Assert.True(BusinessProfileStatus.IsEligibleForAiContext(BusinessProfileStatus.Active));
        Assert.False(BusinessProfileStatus.IsEligibleForAiContext(BusinessProfileStatus.Draft));
        Assert.False(BusinessProfileStatus.IsEligibleForAiContext(BusinessProfileStatus.Archived));
    }

    private static IUser Manager() => new FakeUser
    {
        Key = Actor,
        AllowedSections = ["content", "settings"],
    };

    private static IUser Editor() => new FakeUser
    {
        Key = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        AllowedSections = ["content"],
    };

    private static (
        BusinessProfileService Service,
        InMemoryBusinessProfileStore Store,
        FakeAccessService Access,
        FakeWebsiteRootValidator Roots,
        FakeCultureCatalog Cultures,
        FakeBrandMediaValidator Media,
        FakeKnowledgeContentValidator Knowledge) Create()
    {
        var store = new InMemoryBusinessProfileStore();
        var access = new FakeAccessService { SettingsSection = true };
        var roots = new FakeWebsiteRootValidator();
        roots.ValidRoots.Add(SiteA);
        roots.ValidRoots.Add(SiteB);
        var cultures = new FakeCultureCatalog();
        var media = new FakeBrandMediaValidator();
        media.Existing.Add(LogoOk);
        media.Existing.Add(LogoDenied);
        var knowledge = new FakeKnowledgeContentValidator();
        return (
            new BusinessProfileService(store, access, roots, cultures, media, knowledge),
            store,
            access,
            roots,
            cultures,
            media,
            knowledge);
    }
}
