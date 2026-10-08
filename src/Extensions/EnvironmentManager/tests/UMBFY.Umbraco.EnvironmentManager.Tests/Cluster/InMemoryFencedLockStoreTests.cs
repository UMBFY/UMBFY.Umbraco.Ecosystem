using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Cluster;

/// <summary>
/// In-process model of ENV-13 fenced lock semantics used by unit tests
/// (mirrors NPocoDeploymentStore acquire/renew/validate/release rules).
/// </summary>
public sealed class InMemoryFencedLockStoreTests
{
    [Fact]
    public async Task ConcurrentAcquire_OnlyOneSucceeds()
    {
        var store = new InMemoryFencedLockStore();
        Guid target = Guid.NewGuid();
        var a = NewLock(target, Guid.NewGuid(), "a", fence: 1);
        var b = NewLock(target, Guid.NewGuid(), "b", fence: 1);

        DeploymentLock? first = await store.TryAcquireLockAsync(a);
        DeploymentLock? second = await store.TryAcquireLockAsync(b);

        Assert.NotNull(first);
        Assert.Null(second);
        Assert.Equal(1, first!.FencingToken);
    }

    [Fact]
    public async Task ExpiredLease_TransferIncrementsFence_AndFencesOldOwner()
    {
        var store = new InMemoryFencedLockStore();
        Guid target = Guid.NewGuid();
        Guid deploymentA = Guid.NewGuid();
        Guid deploymentB = Guid.NewGuid();

        DeploymentLock? a = await store.TryAcquireLockAsync(
            NewLock(target, deploymentA, "node-a", fence: 1, leaseMinutes: -1));
        Assert.NotNull(a);

        // Force expiry in store
        store.Expire(target);

        DeploymentLock? b = await store.TryAcquireLockAsync(
            NewLock(target, deploymentB, "node-b", fence: 1));
        Assert.NotNull(b);
        Assert.Equal(2, b!.FencingToken);

        Assert.False(await store.ValidateFenceAsync(target, deploymentA, a!.FencingToken));
        Assert.True(await store.ValidateFenceAsync(target, deploymentB, b.FencingToken));
    }

    [Fact]
    public async Task Renew_RequiresMatchingFence()
    {
        var store = new InMemoryFencedLockStore();
        Guid target = Guid.NewGuid();
        Guid deploymentId = Guid.NewGuid();
        DeploymentLock? acquired = await store.TryAcquireLockAsync(NewLock(target, deploymentId, "n1"));
        Assert.NotNull(acquired);

        Assert.False(await store.TryRenewLockAsync(target, deploymentId, fencingToken: 99, DateTimeOffset.UtcNow.AddHours(1)));
        Assert.True(await store.TryRenewLockAsync(target, deploymentId, acquired!.FencingToken, DateTimeOffset.UtcNow.AddHours(1)));
    }

    [Fact]
    public async Task Release_WithWrongFence_LeavesLock()
    {
        var store = new InMemoryFencedLockStore();
        Guid target = Guid.NewGuid();
        Guid deploymentId = Guid.NewGuid();
        DeploymentLock? acquired = await store.TryAcquireLockAsync(NewLock(target, deploymentId, "n1"));
        Assert.NotNull(acquired);

        await store.ReleaseLockAsync(target, deploymentId, fencingToken: 999);
        Assert.NotNull(await store.GetLockAsync(target));

        await store.ReleaseLockAsync(target, deploymentId, acquired!.FencingToken);
        Assert.Null(await store.GetLockAsync(target));
    }

    private static DeploymentLock NewLock(
        Guid target,
        Guid deploymentId,
        string owner,
        long fence = 1,
        int leaseMinutes = 30) =>
        new(
            target,
            deploymentId,
            owner,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddMinutes(leaseMinutes),
            fencingToken: fence,
            coordinatorNodeIdentity: owner);

    private sealed class InMemoryFencedLockStore
    {
        private readonly ConcurrentDictionary<Guid, DeploymentLock> _locks = new();

        public Task<DeploymentLock?> TryAcquireLockAsync(DeploymentLock model)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            while (true)
            {
                if (!_locks.TryGetValue(model.TargetEnvironmentId, out DeploymentLock? existing))
                {
                    var created = new DeploymentLock(
                        model.TargetEnvironmentId,
                        model.DeploymentId,
                        model.Owner,
                        model.AcquiredUtc,
                        model.LeaseExpiresUtc,
                        model.TargetRemoteIdentity,
                        fencingToken: 1,
                        model.CoordinatorNodeIdentity,
                        now);
                    if (_locks.TryAdd(model.TargetEnvironmentId, created))
                    {
                        return Task.FromResult<DeploymentLock?>(created);
                    }

                    continue;
                }

                bool expired = existing.IsExpired(now);
                bool same = existing.DeploymentId == model.DeploymentId;
                if (!expired && !same)
                {
                    return Task.FromResult<DeploymentLock?>(null);
                }

                long nextFence = same && !expired ? existing.FencingToken : existing.FencingToken + 1;
                var next = new DeploymentLock(
                    model.TargetEnvironmentId,
                    model.DeploymentId,
                    model.Owner,
                    same && !expired ? existing.AcquiredUtc : model.AcquiredUtc,
                    model.LeaseExpiresUtc,
                    model.TargetRemoteIdentity,
                    nextFence,
                    model.CoordinatorNodeIdentity,
                    now);
                if (_locks.TryUpdate(model.TargetEnvironmentId, next, existing))
                {
                    return Task.FromResult<DeploymentLock?>(next);
                }
            }
        }

        public Task<bool> TryRenewLockAsync(
            Guid targetEnvironmentId,
            Guid deploymentId,
            long fencingToken,
            DateTimeOffset leaseExpiresUtc)
        {
            if (!_locks.TryGetValue(targetEnvironmentId, out DeploymentLock? existing))
            {
                return Task.FromResult(false);
            }

            if (existing.DeploymentId != deploymentId
                || existing.FencingToken != fencingToken
                || existing.IsExpired(DateTimeOffset.UtcNow))
            {
                return Task.FromResult(false);
            }

            var renewed = new DeploymentLock(
                existing.TargetEnvironmentId,
                existing.DeploymentId,
                existing.Owner,
                existing.AcquiredUtc,
                leaseExpiresUtc,
                existing.TargetRemoteIdentity,
                existing.FencingToken,
                existing.CoordinatorNodeIdentity,
                DateTimeOffset.UtcNow);
            return Task.FromResult(_locks.TryUpdate(targetEnvironmentId, renewed, existing));
        }

        public Task<bool> ValidateFenceAsync(Guid targetEnvironmentId, Guid deploymentId, long fencingToken)
        {
            if (!_locks.TryGetValue(targetEnvironmentId, out DeploymentLock? existing))
            {
                return Task.FromResult(false);
            }

            bool valid = existing.DeploymentId == deploymentId
                         && existing.FencingToken == fencingToken
                         && !existing.IsExpired(DateTimeOffset.UtcNow);
            return Task.FromResult(valid);
        }

        public Task ReleaseLockAsync(Guid targetEnvironmentId, Guid deploymentId, long? fencingToken = null)
        {
            if (!_locks.TryGetValue(targetEnvironmentId, out DeploymentLock? existing))
            {
                return Task.CompletedTask;
            }

            if (existing.DeploymentId != deploymentId)
            {
                return Task.CompletedTask;
            }

            if (fencingToken is long fence && existing.FencingToken != fence)
            {
                return Task.CompletedTask;
            }

            _locks.TryRemove(new KeyValuePair<Guid, DeploymentLock>(targetEnvironmentId, existing));
            return Task.CompletedTask;
        }

        public Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId) =>
            Task.FromResult(_locks.TryGetValue(targetEnvironmentId, out DeploymentLock? l) ? l : null);

        public void Expire(Guid targetEnvironmentId)
        {
            if (!_locks.TryGetValue(targetEnvironmentId, out DeploymentLock? existing))
            {
                return;
            }

            var expired = new DeploymentLock(
                existing.TargetEnvironmentId,
                existing.DeploymentId,
                existing.Owner,
                existing.AcquiredUtc,
                DateTimeOffset.UtcNow.AddMinutes(-1),
                existing.TargetRemoteIdentity,
                existing.FencingToken,
                existing.CoordinatorNodeIdentity,
                existing.LastRenewedUtc);
            _locks.TryUpdate(targetEnvironmentId, expired, existing);
        }
    }
}
