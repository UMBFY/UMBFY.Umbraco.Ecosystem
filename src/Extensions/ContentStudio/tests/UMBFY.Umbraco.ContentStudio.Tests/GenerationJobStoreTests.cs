using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class GenerationJobStoreTests
{
    private static readonly Guid Site = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Content = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Actor = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Connection = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task Create_IsIdempotent_OnSameKey()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto first = QueuedJob("idem-1");
        GenerationJobCreateResult a = await store.CreateAsync(first, Audit(first), default);
        GenerationJobDto second = QueuedJob("idem-1");
        second.Id = Guid.NewGuid();
        GenerationJobCreateResult b = await store.CreateAsync(second, Audit(second), default);

        Assert.True(a.Created);
        Assert.False(b.Created);
        Assert.Equal(a.Job.Id, b.Job.Id);
        Assert.Equal(1, await store.CountByStateAsync(GenerationJobStates.Queued));
    }

    [Fact]
    public async Task ConcurrentClaim_OnlyOneWorkerWins()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("claim-1");
        await store.CreateAsync(job, Audit(job), default);

        var winners = new List<string>();
        var tasks = Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
        {
            GenerationJobDto? claimed = await store.TryClaimNextAsync(
                $"worker-{i}",
                DateTime.UtcNow.AddMinutes(2),
                DateTime.UtcNow);
            if (claimed is not null)
            {
                lock (winners)
                    winners.Add($"worker-{i}");
            }
        })).ToArray();

        await Task.WhenAll(tasks);
        Assert.Single(winners);
        GenerationJobDto? running = await store.GetAsync(job.Id);
        Assert.Equal(GenerationJobStates.Running, running!.State);
        Assert.Equal(winners[0], running.LeaseOwner);
    }

    [Fact]
    public async Task Heartbeat_KeepsTheClaimedRevision_SoTheResultIsAccepted()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("heartbeat-1");
        await store.CreateAsync(job, Audit(job), default);
        GenerationJobDto claimed = (await store.TryClaimNextAsync("node-a", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow))!;
        for (int i = 0; i < 3; i++)
            Assert.True(await store.TryHeartbeatAsync(job.Id, "node-a", claimed.Revision, DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow));

        claimed.ProposalId = Guid.NewGuid();
        claimed.CompletedUtc = DateTime.UtcNow;

        Assert.True(await store.TryCompleteAsync(
            claimed, "node-a", claimed.Revision, Audit(job, GenerationJobAuditActions.JobCompleted), usage: null));
    }

    [Fact]
    public async Task LeaseLoss_CannotWriteResult()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("lease-1");
        await store.CreateAsync(job, Audit(job), default);
        // Claim with an already-expired lease so recovery can requeue it.
        GenerationJobDto claimed = (await store.TryClaimNextAsync(
            "owner-a",
            DateTime.UtcNow.AddMinutes(-1),
            DateTime.UtcNow.AddMinutes(-2)))!;
        int lostRevision = claimed.Revision;

        await store.RecoverExpiredLeasesAsync(DateTime.UtcNow, maxAttempts: 3);
        GenerationJobDto reclaimed = (await store.TryClaimNextAsync("owner-b", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow))!;

        claimed.ActualTokens = 99;
        claimed.ProposalId = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        claimed.CompletedUtc = DateTime.UtcNow;
        bool wrote = await store.TryCompleteAsync(
            claimed,
            "owner-a",
            lostRevision,
            Audit(claimed, GenerationJobAuditActions.JobCompleted),
            usage: null);

        Assert.False(wrote);
        GenerationJobDto? current = await store.GetAsync(job.Id);
        Assert.Equal(GenerationJobStates.Running, current!.State);
        Assert.Equal("owner-b", current.LeaseOwner);
        Assert.Equal(reclaimed.Revision, current.Revision);
    }

    [Fact]
    public async Task Cancel_QueuedBecomesCancelled_AndIsIdempotent()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("cancel-1");
        await store.CreateAsync(job, Audit(job), default);

        GenerationJobCancelResult first = await store.TryCancelAsync(job.Id, Actor, DateTime.UtcNow, Audit(job, GenerationJobAuditActions.JobCancelled));
        GenerationJobCancelResult second = await store.TryCancelAsync(job.Id, Actor, DateTime.UtcNow, Audit(job, GenerationJobAuditActions.JobCancelled));

        Assert.True(first.Changed);
        Assert.Equal(GenerationJobStates.Cancelled, first.Job!.State);
        Assert.False(second.Changed);
        Assert.True(second.AlreadyTerminal);
    }

    [Fact]
    public async Task Cancel_RunningRecordsRequest_WorkerObserves()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("cancel-run");
        await store.CreateAsync(job, Audit(job), default);
        GenerationJobDto claimed = (await store.TryClaimNextAsync("owner-a", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow))!;

        GenerationJobCancelResult cancel = await store.TryCancelAsync(claimed.Id, Actor, DateTime.UtcNow, Audit(claimed, GenerationJobAuditActions.JobCancelled));
        Assert.True(cancel.Changed);
        Assert.Equal(GenerationJobStates.Running, cancel.Job!.State);
        Assert.NotNull(cancel.Job.CancelRequestedUtc);

        claimed = (await store.GetAsync(claimed.Id))!;
        claimed.FailureMessageScrubbed = "Cancelled.";
        claimed.CompletedUtc = DateTime.UtcNow;
        bool cancelled = await store.TryCancelRunningAsync(
            claimed,
            "owner-a",
            claimed.Revision,
            Audit(claimed, GenerationJobAuditActions.JobCancelled));
        Assert.True(cancelled);
        Assert.Equal(GenerationJobStates.Cancelled, (await store.GetAsync(claimed.Id))!.State);
    }

    [Fact]
    public async Task Retention_DeletesTerminalOnly_AndAuditsCounts()
    {
        InMemoryGenerationJobStore store = new();

        GenerationJobDto keepActive = QueuedJob("retain-keep");
        keepActive.ExpiresUtc = DateTime.UtcNow.AddMinutes(-1);
        await store.CreateAsync(keepActive, Audit(keepActive), default);

        GenerationJobDto purge = QueuedJob("retain-purge");
        purge.ExpiresUtc = DateTime.UtcNow.AddMinutes(-1);
        await store.CreateAsync(purge, Audit(purge), default);
        await store.TryCancelAsync(purge.Id, Actor, DateTime.UtcNow, Audit(purge, GenerationJobAuditActions.JobCancelled));

        int deleted = await store.DeleteExpiredTerminalJobsAsync(DateTime.UtcNow, batchSize: 50, Actor);
        Assert.Equal(1, deleted);
        Assert.Null(await store.GetAsync(purge.Id));
        Assert.NotNull(await store.GetAsync(keepActive.Id));
        Assert.Equal(GenerationJobStates.Queued, (await store.GetAsync(keepActive.Id))!.State);
        Assert.Contains(store.AuditTrail, a => a.Action == GenerationJobAuditActions.RetentionPurged
            && a.Detail != null
            && a.Detail.Contains("deletedJobs=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task RecoverExpired_RequeuesWithinAttemptBudget()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("recover-1");
        job.MaxAttempts = 3;
        await store.CreateAsync(job, Audit(job), default);
        GenerationJobDto claimed = (await store.TryClaimNextAsync("owner", DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(-2)))!;
        Assert.Equal(1, claimed.AttemptCount);

        int recovered = await store.RecoverExpiredLeasesAsync(DateTime.UtcNow, maxAttempts: 3);
        Assert.Equal(1, recovered);
        GenerationJobDto? after = await store.GetAsync(job.Id);
        Assert.Equal(GenerationJobStates.Queued, after!.State);
        Assert.Equal(string.Empty, after.LeaseOwner);
    }

    [Fact]
    public async Task Service_SubmitGetCancel_AndFakeExecutorCompletes()
    {
        var store = new InMemoryGenerationJobStore();
        var access = new FakeAccessService();
        var options = new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions
        {
            Enabled = true,
            MaxQueuedJobs = 100,
            MaxRunningJobs = 10,
            MaxAttempts = 3,
            RetentionDaysTerminalJobs = 30,
        });
        var profiles = new InMemoryBusinessProfileStore();
        var service = new GenerationJobService(
            store,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            BusinessDiscoveryGuardFactory.Create(profiles, access),
            new PassThroughAiRouting(),
            options);
        IUser user = new FakeUser { Key = Actor };

        GenerationJobView created = await service.SubmitAsync(new GenerationJobSubmitRequest
        {
            SiteRootKey = Site,
            ContentKey = Content,
            ProviderConnectionId = Connection,
            ProviderId = "umbfy.test.fake",
            ModelId = "fake-1",
            RequestedRoles = ["title"],
            IdempotencyKey = "svc-1",
            EstimatedUsage = 100,
        }, user);

        Assert.Equal(GenerationJobStates.Queued, created.State);
        GenerationJobView again = await service.SubmitAsync(new GenerationJobSubmitRequest
        {
            SiteRootKey = Site,
            ContentKey = Content,
            ProviderConnectionId = Connection,
            ProviderId = "umbfy.test.fake",
            ModelId = "fake-1",
            RequestedRoles = ["title"],
            IdempotencyKey = "svc-1",
            EstimatedUsage = 100,
        }, user);
        Assert.Equal(created.Id, again.Id);

        GenerationJobDto claimed = (await store.TryClaimNextAsync("worker", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow))!;
        var executor = new FakeGenerationJobExecutor();
        GenerationJobExecutionResult result = await executor.ExecuteAsync(claimed);
        Assert.True(result.Succeeded);
        Assert.NotEqual(Guid.Empty, result.ProposalId);
        claimed.ProposalId = result.ProposalId;
        claimed.ActualTokens = result.InputTokens + result.OutputTokens;
        claimed.CompletedUtc = DateTime.UtcNow;
        Assert.True(await store.TryCompleteAsync(
            claimed,
            "worker",
            claimed.Revision,
            Audit(claimed, GenerationJobAuditActions.JobCompleted),
            new GenerationUsageDto
            {
                Id = Guid.NewGuid(),
                JobId = claimed.Id,
                AttemptNumber = claimed.AttemptCount,
                SiteRootKey = Site,
                PrincipalKey = Actor,
                DayUtc = DateTime.UtcNow.Date,
                ProviderId = "umbfy.test.fake",
                ModelId = "fake-1",
                InputTokens = result.InputTokens,
                OutputTokens = result.OutputTokens,
                Estimated = true,
                CreatedUtc = DateTime.UtcNow,
            }));

        GenerationJobView? view = await service.GetAuthorizedAsync(created.Id, user);
        Assert.Equal(GenerationJobStates.Completed, view!.State);
        Assert.Equal(result.ProposalId, view.ProposalId);
        Assert.Equal(FakeGenerationJobExecutor.FakeInputTokens + FakeGenerationJobExecutor.FakeOutputTokens, view.ActualUsage);
    }

    [Fact]
    public async Task Complete_WithoutProposalId_IsRejected()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = QueuedJob("no-proposal");
        await store.CreateAsync(job, Audit(job), default);
        GenerationJobDto claimed = (await store.TryClaimNextAsync("worker", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow))!;
        claimed.CompletedUtc = DateTime.UtcNow;

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.TryCompleteAsync(
            claimed,
            "worker",
            claimed.Revision,
            Audit(claimed, GenerationJobAuditActions.JobCompleted),
            usage: null));
    }

    [Fact]
    public async Task FakeExecutor_SucceedsOnlyWithProposalId_ForWorkerCompletePath()
    {
        var executor = new FakeGenerationJobExecutor();
        GenerationJobExecutionResult result = await executor.ExecuteAsync(QueuedJob("fake-complete"));
        Assert.True(result.Succeeded);
        Assert.NotEqual(Guid.Empty, result.ProposalId);
        Assert.False(result.AlreadyCompleted);
    }

    [Fact]
    public async Task Service_RejectsWhenUpdatePermissionMissing()
    {
        var store = new InMemoryGenerationJobStore();
        var access = new FakeAccessService();
        access.DeniedUpdate.Add(Content);
        var profiles = new InMemoryBusinessProfileStore();
        var service = new GenerationJobService(
            store,
            access,
            new StubGenerationContentReaderForJobs(null),
            new NullContextIntelligenceAssembler(),
            BusinessDiscoveryGuardFactory.Create(profiles, access),
            new PassThroughAiRouting(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()));

        await Assert.ThrowsAsync<GenerationJobValidationException>(() => service.SubmitAsync(
            new GenerationJobSubmitRequest
            {
                SiteRootKey = Site,
                ContentKey = Content,
                ProviderConnectionId = Connection,
                EstimatedUsage = 10,
            },
            new FakeUser { Key = Actor }));
    }

    private static GenerationJobDto QueuedJob(string idempotencyKey) => new()
    {
        Id = Guid.NewGuid(),
        State = GenerationJobStates.Queued,
        Revision = 1,
        SiteRootKey = Site,
        ContentKey = Content,
        Culture = string.Empty,
        Segment = string.Empty,
        ScopeKind = "Improve",
        JobType = "generate-fields",
        RequestedRolesJson = "[\"title\"]",
        RequestedByPrincipalKey = Actor,
        PermissionSnapshotHash = "hash",
        ProviderConnectionId = Connection,
        ProviderId = "umbfy.test.fake",
        ModelId = "fake-1",
        PromptTemplateVersion = "m3.3-fake-v1",
        ContentVersionId = "v1",
        SchemaFingerprint = "fp",
        MappingRevision = 1,
        IdempotencyKey = idempotencyKey,
        AttemptCount = 0,
        MaxAttempts = 3,
        LeaseOwner = string.Empty,
        LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
        CancelRequestedBy = Guid.Empty,
        EstimatedTokens = 100,
        UsageEstimated = true,
        CorrelationId = Guid.NewGuid(),
        CreatedUtc = DateTime.UtcNow,
        UpdatedUtc = DateTime.UtcNow,
        ExpiresUtc = DateTime.UtcNow.AddDays(30),
    };

    private static GenerationJobAuditDto Audit(GenerationJobDto job, string action = GenerationJobAuditActions.JobRequested) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = DateTime.UtcNow,
            ActorKey = Actor,
            Action = action,
            JobId = job.Id,
            CorrelationId = job.CorrelationId,
            Detail = "test",
        };
}
