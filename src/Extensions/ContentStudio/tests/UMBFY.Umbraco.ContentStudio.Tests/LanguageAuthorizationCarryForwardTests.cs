using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// M3.10.6 security carry-forward: users who retain document Browse/Update but lose a language
/// must not submit, replay, view, apply or revert culture-scoped operations for that language.
/// </summary>
public sealed class LanguageAuthorizationCarryForwardTests
{
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Content = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Actor = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Connection = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task Job_Submit_DeniedCulture_ThrowsValidation_EvenWithDocumentUpdate()
    {
        (GenerationJobService service, FakeCultureCatalog cultures) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        cultures.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "da-DK" };

        GenerationJobSubmitRequest request = BaseRequest("lang-submit");
        request.Culture = "da-DK";

        GenerationJobValidationException ex = await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.SubmitAsync(request, user));
        Assert.Contains("Language permission", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Job_IdempotentReplay_LanguageRevoked_BlocksWithoutSecondJob()
    {
        (GenerationJobService service, FakeCultureCatalog cultures) = CreateJobService();
        var storeField = typeof(GenerationJobService)
            .GetField("_store", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        // Use CreateJobServiceWithStore for counting.
        (GenerationJobService svc, InMemoryGenerationJobStore store, FakeCultureCatalog cultures2) = CreateJobServiceWithStore();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("lang-replay");
        request.Culture = "da-DK";

        GenerationJobView created = await svc.SubmitAsync(request, user);
        cultures2.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "da-DK" };

        await Assert.ThrowsAsync<GenerationJobValidationException>(() => svc.SubmitAsync(request, user));
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
        Assert.NotNull(await store.GetAsync(created.Id));
    }

    [Fact]
    public async Task Job_GetAuthorized_DeniedCulture_ReturnsNull()
    {
        (GenerationJobService svc, InMemoryGenerationJobStore store, FakeCultureCatalog cultures) = CreateJobServiceWithStore();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("lang-get");
        request.Culture = "da-DK";

        GenerationJobView created = await svc.SubmitAsync(request, user);
        cultures.UserDeniedCultures[Actor] = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "da-DK" };

        GenerationJobView? viewed = await svc.GetAuthorizedAsync(created.Id, user);
        Assert.Null(viewed);
    }

    [Fact]
    public async Task Job_SamePrincipal_AllowedCulture_StillReplays()
    {
        (GenerationJobService svc, InMemoryGenerationJobStore store, _) = CreateJobServiceWithStore();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("lang-ok");
        request.Culture = "en-US";

        GenerationJobView first = await svc.SubmitAsync(request, user);
        GenerationJobView second = await svc.SubmitAsync(request, user);
        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    private static (GenerationJobService service, FakeCultureCatalog cultures) CreateJobService()
    {
        (_, _, FakeCultureCatalog cultures) = CreateJobServiceWithStore();
        // Recreate to return service + cultures; callers needing store use WithStore.
        var store = new InMemoryGenerationJobStore();
        var access = new FakeAccessService();
        var profiles = new InMemoryBusinessProfileStore();
        cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
        var service = new GenerationJobService(
            store,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            BusinessDiscoveryGuardFactory.Create(profiles, access),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
            {
                Enabled = true,
                MaxQueuedJobs = 100,
                MaxRunningJobs = 10,
                MaxAttempts = 3,
                RetentionDaysTerminalJobs = 30,
            }),
            cultures);
        return (service, cultures);
    }

    private static (GenerationJobService service, InMemoryGenerationJobStore store, FakeCultureCatalog cultures)
        CreateJobServiceWithStore()
    {
        var store = new InMemoryGenerationJobStore();
        var access = new FakeAccessService();
        var profiles = new InMemoryBusinessProfileStore();
        var cultures = new FakeCultureCatalog { AllowAllCulturesSentinel = true };
        var service = new GenerationJobService(
            store,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            BusinessDiscoveryGuardFactory.Create(profiles, access),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
            {
                Enabled = true,
                MaxQueuedJobs = 100,
                MaxRunningJobs = 10,
                MaxAttempts = 3,
                RetentionDaysTerminalJobs = 30,
            }),
            cultures);
        return (service, store, cultures);
    }

    private static GenerationJobSubmitRequest BaseRequest(string idempotencyKey) =>
        new()
        {
            SiteRootKey = Site,
            ContentKey = Content,
            ProviderConnectionId = Connection,
            ProviderId = "umbfy.test.fake",
            ModelId = "fake-1",
            RequestedRoles = ["title"],
            IdempotencyKey = idempotencyKey,
            EstimatedUsage = 100,
            ScopeKind = "Improve",
            JobType = "generate-fields",
        };
}
