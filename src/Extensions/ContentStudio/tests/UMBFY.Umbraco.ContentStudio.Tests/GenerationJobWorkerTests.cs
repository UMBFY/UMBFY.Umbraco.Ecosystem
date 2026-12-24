using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class GenerationJobWorkerTests
{
    [Fact]
    public async Task Shutdown_RequeuesOwnJob_AndLeavesOtherNodesAlone()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto other = Job("other");
        await store.CreateAsync(other, new GenerationJobAuditDto { Id = Guid.NewGuid(), JobId = other.Id });
        await store.TryClaimNextAsync("other-node", DateTime.UtcNow.AddMinutes(2), DateTime.UtcNow);
        GenerationJobDto own = Job("own");
        await store.CreateAsync(own, new GenerationJobAuditDto { Id = Guid.NewGuid(), JobId = own.Id });

        var executor = new BlockingExecutor();
        await using ServiceProvider provider = Services(store, executor);
        using GenerationJobWorker worker = Worker(provider);

        await worker.StartAsync(CancellationToken.None);
        await executor.Started.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await worker.StopAsync(CancellationToken.None);

        for (int i = 0; i < 100 && (await store.GetAsync(own.Id))!.State != GenerationJobStates.Queued; i++)
            await Task.Delay(20);

        Assert.Equal(GenerationJobStates.Queued, (await store.GetAsync(own.Id))!.State);
        GenerationJobDto untouched = (await store.GetAsync(other.Id))!;
        Assert.Equal(GenerationJobStates.Running, untouched.State);
        Assert.Equal("other-node", untouched.LeaseOwner);
    }

    [Fact]
    public async Task AReachedLimit_ContinuesWithEachNextModel_UntilOneFinishesOrNoneIsLeft()
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobRouteStep[] steps = [Step("a"), Step("b"), Step("c")];
        GenerationJobDto job = Job("route");
        (job.ProviderConnectionId, job.ProviderId, job.ModelId) = (steps[0].ConnectionId, steps[0].ProviderId, steps[0].ModelId);
        job.AiRouteJson = new GenerationJobRoute(steps[0], [steps[1], steps[2]]).Serialize();
        await store.CreateAsync(job, new GenerationJobAuditDto { Id = Guid.NewGuid(), JobId = job.Id });
        var executor = new RefusingExecutor(
            GenerationJobFailureKinds.ServiceLimit, GenerationJobFailureKinds.BlockedByPolicy, GenerationJobFailureKinds.ServiceLimit);

        await using ServiceProvider provider = Services(store, executor);
        using GenerationJobWorker worker = Worker(provider);
        await worker.StartAsync(CancellationToken.None);
        for (int i = 0; i < 1000 && (await store.GetAsync(job.Id))!.State != GenerationJobStates.Failed; i++)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        GenerationJobDto done = (await store.GetAsync(job.Id))!;
        Assert.Equal(["a", "b", "c"], executor.Models);
        Assert.Equal(GenerationJobStates.Failed, done.State);
        Assert.Equal(GenerationJobFailureKinds.ServiceLimit, done.FailureKind);
        GenerationJobView view = GenerationJobService.ToView(done);
        Assert.Equal("Name c", view.AiName);
        Assert.Equal(["Name a", "Name b"], view.SwitchedFrom);

        // It is still the request for the first model, and only a later model has its own frozen configuration.
        Assert.Equal((steps[0].ConnectionId, steps[0].ProviderId, "a"), GenerationJobRoute.RequestedBy(done));
        Assert.Equal("print c", GenerationJobRoute.Fingerprint(done, "print a"));
        Assert.Equal("print a", GenerationJobRoute.Fingerprint(job, "print a"));

        static GenerationJobRouteStep Step(string model) => new(Guid.NewGuid(), "provider-" + model, model, "print " + model, "Name " + model);
    }

    [Theory]
    [InlineData(GenerationJobFailureKinds.ProviderConfiguration)]
    [InlineData(GenerationJobFailureKinds.BlockedByPolicy)]
    [InlineData(GenerationJobFailureKinds.ExecutorFailed)]
    public async Task AnotherFailure_NeverSwitchesTheModel(string kind)
    {
        InMemoryGenerationJobStore store = new();
        GenerationJobDto job = Job("no-switch");
        job.AiRouteJson = new GenerationJobRoute(
            new(Guid.NewGuid(), "p", "a", "a", "a"), [new(Guid.NewGuid(), "p", "b", "b", "b")]).Serialize();
        await store.CreateAsync(job, new GenerationJobAuditDto { Id = Guid.NewGuid(), JobId = job.Id });
        var executor = new RefusingExecutor(kind);

        await using ServiceProvider provider = Services(store, executor);
        using GenerationJobWorker worker = Worker(provider);
        await worker.StartAsync(CancellationToken.None);
        for (int i = 0; i < 500 && (await store.GetAsync(job.Id))!.State != GenerationJobStates.Failed; i++)
            await Task.Delay(20);
        await worker.StopAsync(CancellationToken.None);

        Assert.Equal(kind, (await store.GetAsync(job.Id))!.FailureKind);
        Assert.Single(executor.Models);
    }

    private static ServiceProvider Services(IGenerationJobStore store, IGenerationJobExecutor executor)
    {
        var services = new ServiceCollection();
        services.AddSingleton(store);
        services.AddSingleton(executor);
        services.AddSingleton<IBusinessDiscoveryApplyService>(new NoApplies());
        services.AddSingleton<IGeneratedPictureStore>(new NoPictures());
        return services.BuildServiceProvider();
    }

    private static GenerationJobWorker Worker(ServiceProvider provider) => new(
        provider.GetRequiredService<IServiceScopeFactory>(),
        new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
        NullLogger<GenerationJobWorker>.Instance);

    private sealed class RefusingExecutor(params string[] kinds) : IGenerationJobExecutor
    {
        public List<string> Models { get; } = [];

        public Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
        {
            Models.Add(job.ModelId);
            return Task.FromResult(new GenerationJobExecutionResult
            {
                Succeeded = false,
                FailureKind = kinds[Models.Count - 1],
                FailureMessageScrubbed = "Refused.",
            });
        }
    }

    private static GenerationJobDto Job(string key) => new()
    {
        Id = Guid.NewGuid(),
        State = GenerationJobStates.Queued,
        IdempotencyKey = key,
        MaxAttempts = 3,
        CorrelationId = Guid.NewGuid(),
        CreatedUtc = DateTime.UtcNow,
        UpdatedUtc = DateTime.UtcNow,
        ExpiresUtc = DateTime.UtcNow.AddDays(1),
        LeaseOwner = string.Empty,
        LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
    };

    private sealed class BlockingExecutor : IGenerationJobExecutor
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<GenerationJobExecutionResult> ExecuteAsync(GenerationJobDto job, CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException();
        }
    }

    private sealed class NoPictures : IGeneratedPictureStore
    {
        public Task SaveAsync(GeneratedPictureDto picture, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<GeneratedPictureDto?> GetAsync(Guid jobId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<GeneratedPictureDto>> ListWaitingAsync(Guid planProposalId, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task MarkApprovedAsync(Guid jobId, Guid mediaKey, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> DeleteExpiredAsync(DateTime nowUtc, CancellationToken cancellationToken = default) => Task.FromResult(0);
    }

    private sealed class NoApplies : IBusinessDiscoveryApplyService
    {
        public Task<BusinessDiscoveryProposalView> ApplyAcceptedAsync(
            Guid profileId, Guid proposalId, BusinessDiscoveryApplyRequest request, IUser user, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<BusinessDiscoveryProposalView> ReconcileApplyAsync(
            Guid profileId, Guid proposalId, int expectedProposalRevision, IUser user, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<int> RecoverAbandonedAppliesAsync(DateTime nowUtc, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);
    }
}
