using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Mandatory security regressions for generation-job and (paired with ProposalApplyRevertTests)
/// proposal apply/revert idempotency authorization.
/// </summary>
public sealed class IdempotencyAuthorizationTests
{
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Content = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid OtherSite = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaa0002");
    private static readonly Guid OtherContent = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbb0002");
    private static readonly Guid Actor = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid OtherActor = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccc0002");
    private static readonly Guid Connection = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task Job_SamePrincipal_ValidReplay_ReturnsSameJob_WithoutSecondCreate()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("job-idem-1");

        GenerationJobView first = await service.SubmitAsync(request, user);
        GenerationJobView second = await service.SubmitAsync(request, user);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
        Assert.Equal(Actor, second.RequestedByPrincipalKey);
    }

    [Fact]
    public async Task Job_DifferentPrincipal_Replay_DoesNotDiscloseJob()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser owner = new FakeUser { Key = Actor };
        IUser attacker = new FakeUser { Key = OtherActor };

        GenerationJobView created = await service.SubmitAsync(BaseRequest("shared-key"), owner);
        Assert.NotEqual(Guid.Empty, created.Id);

        GenerationJobNotFoundException ex = await Assert.ThrowsAsync<GenerationJobNotFoundException>(() =>
            service.SubmitAsync(BaseRequest("shared-key"), attacker));

        Assert.DoesNotContain(created.Id.ToString("N"), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(created.Id.ToString(), ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(Guid.Empty, created.ProposalId);
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
        // Submit must not return the foreign job; GetAuthorizedAsync remains a separate browse path.
        Assert.Equal(typeof(GenerationJobNotFoundException), ex.GetType());
    }

    [Fact]
    public async Task Job_PermissionRevokedAfterCreate_BlocksReplay()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, FakeAccessService access) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("revoked-key");

        GenerationJobView created = await service.SubmitAsync(request, user);
        access.DeniedUpdate.Add(Content);

        await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.SubmitAsync(request, user));

        // Persisted job remains; replay must not mint a second job.
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
        Assert.NotNull(await store.GetAsync(created.Id));
    }

    [Fact]
    public async Task Job_CrossWebsiteReplay_RejectsConflictingIdentity()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };

        await service.SubmitAsync(BaseRequest("site-key"), user);
        GenerationJobSubmitRequest foreign = BaseRequest("site-key");
        foreign.SiteRootKey = OtherSite;
        foreign.ContentKey = OtherContent;

        GenerationJobValidationException ex = await Assert.ThrowsAsync<GenerationJobValidationException>(() =>
            service.SubmitAsync(foreign, user));
        Assert.Contains("idempotency key", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task Job_CrossCultureReplay_RejectsConflictingIdentity()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest en = BaseRequest("culture-key");
        en.Culture = "en-US";

        await service.SubmitAsync(en, user);
        GenerationJobSubmitRequest da = BaseRequest("culture-key");
        da.Culture = "da-DK";

        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(da, user));
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task Job_SameKeyDifferentOperation_RejectsConflictingIdentity()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest improve = BaseRequest("op-key");
        improve.ScopeKind = "Improve";

        await service.SubmitAsync(improve, user);
        GenerationJobSubmitRequest create = BaseRequest("op-key");
        create.ScopeKind = "Create";

        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(create, user));
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task Job_SameKeyDifferentProviderOrModel_RejectsConflictingIdentity()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        await service.SubmitAsync(BaseRequest("provider-key"), user);

        GenerationJobSubmitRequest otherModel = BaseRequest("provider-key");
        otherModel.ModelId = "fake-2";
        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(otherModel, user));

        GenerationJobSubmitRequest otherProvider = BaseRequest("provider-key");
        otherProvider.ProviderId = "umbfy.test.other";
        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(otherProvider, user));

        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task Job_SameKeyDifferentRolesBriefOrSegment_RejectsConflictingIdentity()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest first = BaseRequest("settings-key");
        first.Brief = "Original brief";
        first.Segment = "desktop";
        await service.SubmitAsync(first, user);

        GenerationJobSubmitRequest otherRoles = BaseRequest("settings-key");
        otherRoles.Brief = "Original brief";
        otherRoles.Segment = "desktop";
        otherRoles.RequestedRoles = ["title", "seoTitle"];
        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(otherRoles, user));

        GenerationJobSubmitRequest otherBrief = BaseRequest("settings-key");
        otherBrief.Brief = "Changed brief";
        otherBrief.Segment = "desktop";
        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(otherBrief, user));

        GenerationJobSubmitRequest otherSegment = BaseRequest("settings-key");
        otherSegment.Brief = "Original brief";
        otherSegment.Segment = "mobile";
        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(otherSegment, user));

        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task Job_ConcurrentDuplicateSubmission_SinglePersistedJob()
    {
        (GenerationJobService service, InMemoryGenerationJobStore store, _) = CreateJobService();
        IUser user = new FakeUser { Key = Actor };
        GenerationJobSubmitRequest request = BaseRequest("concurrent-key");

        GenerationJobView[] results = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => service.SubmitAsync(request, user)));

        Assert.All(results, r => Assert.Equal(results[0].Id, r.Id));
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    private static (GenerationJobService service, InMemoryGenerationJobStore store, FakeAccessService access) CreateJobService()
    {
        var store = new InMemoryGenerationJobStore();
        var access = new FakeAccessService();
        var profiles = new InMemoryBusinessProfileStore();
        var service = new GenerationJobService(
            store,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            BusinessDiscoveryGuardFactory.Create(profiles, access),
            new PassThroughAiRouting(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
            {
                Enabled = true,
                MaxQueuedJobs = 100,
                MaxRunningJobs = 10,
                MaxAttempts = 3,
                RetentionDaysTerminalJobs = 30,
            }));
        return (service, store, access);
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
