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
        var services = new ServiceCollection();
        services.AddSingleton<IGenerationJobStore>(store);
        services.AddSingleton<IGenerationJobExecutor>(executor);
        services.AddSingleton<IBusinessDiscoveryApplyService>(new NoApplies());
        services.AddSingleton<IGeneratedPictureStore>(new NoPictures());
        await using ServiceProvider provider = services.BuildServiceProvider();
        using var worker = new GenerationJobWorker(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new StaticOptionsMonitor<ContentStudioAiJobsOptions>(new ContentStudioAiJobsOptions()),
            NullLogger<GenerationJobWorker>.Instance);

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
