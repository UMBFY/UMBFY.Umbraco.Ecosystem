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

    [Fact]
    public async Task CreateUpdateAndArchive_UsesOptimisticConcurrency()
    {
        (BusinessProfileService service, InMemoryBusinessProfileStore store, _) = Create();
        IUser user = new FakeUser { Key = Actor };

        BusinessProfileView created = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Acme Agency",
                Business = new BusinessDocument
                {
                    Company = { CompanyName = "Acme", Industry = "Digital agency" },
                },
                Brand = new BrandDocument
                {
                    Identity = { BrandName = "Acme", Tagline = "Ship better sites" },
                },
            },
            user);

        Assert.Equal(1, created.Revision);
        Assert.Equal("Acme", created.Business.Company.CompanyName);
        Assert.Equal("Acme", created.Brand.Identity.BrandName);
        Assert.Contains(store.AuditTrail, a => a.Action == BusinessAuditAction.ProfileCreate);

        BusinessProfileView updated = await service.UpdateAsync(
            created.Id,
            new BusinessProfileUpdateRequest
            {
                DisplayName = "Acme Agency",
                Status = BusinessProfileStatus.Approved,
                Business = new BusinessDocument
                {
                    Company = { CompanyName = "Acme Ltd", Industry = "Digital agency" },
                    Offerings =
                    {
                        Services = [new NamedBusinessItem { Name = "Umbraco builds" }],
                    },
                },
                ExpectedRevision = created.Revision,
            },
            user);

        Assert.Equal(2, updated.Revision);
        Assert.Equal(BusinessProfileStatus.Approved, updated.Status);
        Assert.Equal("Acme Ltd", updated.Business.Company.CompanyName);

        await Assert.ThrowsAsync<BusinessProfileConcurrencyException>(() =>
            service.UpdateAsync(
                created.Id,
                new BusinessProfileUpdateRequest
                {
                    DisplayName = "Acme Agency",
                    Status = BusinessProfileStatus.Approved,
                    ExpectedRevision = created.Revision,
                },
                user));

        BusinessProfileView archived = await service.ArchiveAsync(created.Id, updated.Revision, user);
        Assert.Equal(BusinessProfileStatus.Archived, archived.Status);
        Assert.Equal(3, archived.Revision);
    }

    [Fact]
    public async Task AssignSite_ReplacesPriorAssignment_AndRequiresBrowse()
    {
        (BusinessProfileService service, _, FakeAccessService access) = Create();
        IUser user = new FakeUser { Key = Actor };

        BusinessProfileView first = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Profile One" },
            user);
        BusinessProfileView second = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Profile Two" },
            user);

        BusinessSiteAssignmentView assignment = await service.AssignSiteAsync(
            first.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
            user);
        Assert.Equal(first.Id, assignment.ProfileId);

        BusinessSiteAssignmentView moved = await service.AssignSiteAsync(
            second.Id,
            new BusinessSiteAssignmentRequest { SiteRootKey = SiteA },
            user);
        Assert.Equal(second.Id, moved.ProfileId);

        BusinessProfileView? bySite = await service.GetBySiteAsync(SiteA, user);
        Assert.NotNull(bySite);
        Assert.Equal(second.Id, bySite.Id);

        access.DeniedSites.Add(SiteB);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.AssignSiteAsync(
                first.Id,
                new BusinessSiteAssignmentRequest { SiteRootKey = SiteB },
                user));
    }

    [Fact]
    public async Task CultureOverride_InheritsMissingFields()
    {
        (BusinessProfileService service, _, _) = Create();
        IUser user = new FakeUser { Key = Actor };

        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest
            {
                DisplayName = "Localized Co",
                Business = new BusinessDocument
                {
                    Company =
                    {
                        CompanyName = "Localized Co",
                        Description = "Baseline description",
                        Mission = "Baseline mission",
                    },
                },
                Brand = new BrandDocument
                {
                    Voice = { ToneOfVoice = "Professional" },
                },
            },
            user);

        BusinessCultureOverrideView culture = await service.UpsertCultureOverrideAsync(
            profile.Id,
            new BusinessCultureOverrideWriteRequest
            {
                Culture = "da-DK",
                Business = new BusinessDocument
                {
                    Company = { Description = "Dansk beskrivelse" },
                },
            },
            user);

        Assert.Equal("Dansk beskrivelse", culture.EffectiveBusiness.Company.Description);
        Assert.Equal("Localized Co", culture.EffectiveBusiness.Company.CompanyName);
        Assert.Equal("Baseline mission", culture.EffectiveBusiness.Company.Mission);
        Assert.Equal("Professional", culture.EffectiveBrand.Voice.ToneOfVoice);

        BusinessDocument effective = await service.GetEffectiveBusinessAsync(profile.Id, "da-DK", user);
        Assert.Equal("Dansk beskrivelse", effective.Company.Description);
        Assert.Equal("Localized Co", effective.Company.CompanyName);
    }

    [Fact]
    public async Task KnowledgeSource_RegistrationRequiresBrowse_AndDoesNotExtract()
    {
        (BusinessProfileService service, _, FakeAccessService access) = Create();
        IUser user = new FakeUser { Key = Actor };
        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Knowledge Co" },
            user);

        KnowledgeSourceView registered = await service.RegisterKnowledgeSourceAsync(
            profile.Id,
            new KnowledgeSourceWriteRequest
            {
                SourceKind = KnowledgeSourceKind.Manual,
                SiteRootKey = SiteA,
                ManualText = "We build Umbraco sites for agencies.",
                DisplayLabel = "Owner notes",
            },
            user);

        Assert.Equal(KnowledgeSourceStatus.Registered, registered.Status);
        Assert.Null(registered.ExtractedUtc);
        Assert.Equal("We build Umbraco sites for agencies.", registered.ManualText);

        access.DeniedSites.Add(SiteA);
        await Assert.ThrowsAsync<BusinessProfileForbiddenException>(() =>
            service.RegisterKnowledgeSourceAsync(
                profile.Id,
                new KnowledgeSourceWriteRequest
                {
                    SourceKind = KnowledgeSourceKind.ContentNode,
                    SiteRootKey = SiteA,
                    ContentKey = Guid.NewGuid(),
                },
                user));
    }

    [Fact]
    public async Task List_HidesProfilesWhenCallerCannotBrowseAnyAssignedSite()
    {
        (BusinessProfileService service, _, FakeAccessService access) = Create();
        IUser user = new FakeUser { Key = Actor };
        BusinessProfileView profile = await service.CreateAsync(
            new BusinessProfileCreateRequest { DisplayName = "Hidden Co" },
            user);
        await service.AssignSiteAsync(profile.Id, new BusinessSiteAssignmentRequest { SiteRootKey = SiteA }, user);

        access.DeniedSites.Add(SiteA);
        IReadOnlyList<BusinessProfileView> visible = await service.ListAsync(user);
        Assert.DoesNotContain(visible, v => v.Id == profile.Id);
        Assert.Null(await service.GetAsync(profile.Id, user));
    }

    [Fact]
    public void DocumentSerializer_RejectsUnknownSchemaVersion()
    {
        Assert.Throws<BusinessProfileValidationException>(() =>
            BusinessProfileDocumentSerializer.DeserializeBusiness("""{"schemaVersion":"nope"}"""));
        Assert.Throws<BusinessProfileValidationException>(() =>
            BusinessProfileDocumentSerializer.DeserializeBrand("""{"schemaVersion":"nope"}"""));
    }

    private static (BusinessProfileService Service, InMemoryBusinessProfileStore Store, FakeAccessService Access) Create()
    {
        var store = new InMemoryBusinessProfileStore();
        var access = new FakeAccessService();
        return (new BusinessProfileService(store, access), store, access);
    }
}
