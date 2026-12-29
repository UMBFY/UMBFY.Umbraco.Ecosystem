using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.HubConfiguration;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using UMBFY.Umbraco.Shared.Configuration;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.HostTests;

[Collection(CollaborationHostCollection.Name)]
public sealed class ActivityHistoryHostTests(CollaborationHost host)
{
    [Fact]
    public async Task Upgrade_FromReservations_CreatesActivityTable_AndRetryPreservesRows()
    {
        ActivityHistoryStore store = host.Get<ActivityHistoryStore>();
        IDiscussionStore discussions = host.Get<IDiscussionStore>();
        Guid actor = Guid.NewGuid(), resource = Guid.NewGuid();
        DiscussionResource page = new("content", resource);
        DiscussionThread original = discussions.CreateThread(page, new(actor, "Editor"), "Existing discussion");
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            scope.Database.Execute($"DROP TABLE {ActivityHistoryRow.Table}");
            scope.Complete();
        }

        ExecutedMigrationPlan first = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
            new CollaborationPackageMigrationPlan(), "collaboration-v2-edit-reservations");
        Assert.True(first.Successful, first.Exception?.ToString());
        store.Append(Row(actor, resource, DateTime.UtcNow, thread: original.ThreadKey));
        ExecutedMigrationPlan retry = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
            new CollaborationPackageMigrationPlan(), "collaboration-v2-edit-reservations");
        Assert.True(retry.Successful, retry.Exception?.ToString());
        Assert.Equal(original.ThreadKey, Assert.Single(store.List(long.MaxValue, DateTime.UtcNow.AddDays(-1),
            null, null, null, actor)).ThreadKey);
        Assert.Equal("Existing discussion", discussions.FindThread(page, original.ThreadKey)!.Body);
    }

    [Fact]
    public void RetentionAndFilters_UseUtcBoundary_AndCleanupIsBoundedAndRepeatable()
    {
        ActivityHistoryStore store = host.Get<ActivityHistoryStore>();
        Guid actor = Guid.NewGuid(), other = Guid.NewGuid(), resource = Guid.NewGuid();
        // Keep the artificial cutoff inside the default policy so the background worker cannot race this test.
        DateTime cutoff = DateTime.UtcNow.Date.AddDays(-1);
        using (IScope scope = host.Get<IScopeProvider>().CreateScope())
        {
            for (int i = 0; i < 102; i++)
                scope.Database.Insert(Row(actor, resource, cutoff.AddMinutes(-1)));
            scope.Complete();
        }
        store.Append(Row(actor, resource, cutoff));
        store.Append(Row(actor, resource, cutoff.AddMinutes(1), kind: "media"));
        store.Append(Row(actor, resource, cutoff.AddMinutes(2), eventType: "published"));
        store.Append(Row(other, resource, cutoff.AddMinutes(3)));
        store.Append(Row(actor, resource, cutoff.AddMinutes(4)));

        Assert.Equal(100, store.List(long.MaxValue, cutoff.AddDays(-1), cutoff, null, null, actor).Count);
        var newest = store.List(long.MaxValue, cutoff, cutoff.AddMinutes(4), null, null, actor);
        Assert.Equal(3, newest.Count);
        Assert.Equal("published", newest[0].EventType);
        Assert.Equal("media", newest[1].ResourceType);
        Assert.Equal(cutoff, newest[2].CreatedUtc);
        Assert.Equal(newest.Skip(1).Select(r => r.Id), store.List(newest[0].Id, cutoff,
            cutoff.AddMinutes(4), null, null, actor).Select(r => r.Id));
        Assert.Single(store.List(long.MaxValue, cutoff, cutoff.AddMinutes(4), "content", "saved", actor));

        IDiscussionStore discussions = host.Get<IDiscussionStore>();
        DiscussionThread thread = discussions.CreateThread(new("content", resource), new(actor, "Editor"), "Keep this");
        store.DeleteExpired(cutoff);
        Assert.Equal(2, store.List(long.MaxValue, cutoff.AddDays(-1), cutoff, null, null, actor).Count);
        store.DeleteExpired(cutoff);
        store.DeleteExpired(cutoff);
        Assert.Empty(store.List(long.MaxValue, cutoff.AddDays(-1), cutoff, null, null, actor));
        Assert.Equal(4, store.List(long.MaxValue, cutoff, null, null, null, actor).Count);
        Assert.Single(store.List(long.MaxValue, cutoff, null, null, null, other));
        Assert.Equal("Keep this", discussions.FindThread(new("content", resource), thread.ThreadKey)!.Body);
    }

    [Fact]
    public async Task HubPolicy_PersistsAndRejectsInvalidValues_WithoutChangingPolicy()
    {
        var provider = Assert.Single(host.Get<IEnumerable<IUmbfyPackageConfigurationProvider>>()
            .OfType<CollaborationConfigurationProvider>());
        var settings = host.Get<ActivityHistorySettings>();
        ActivityHistoryOptions original = settings.Get();
        const string key = "activityHistory.retentionDays";
        UmbfyPackageConfigurationValue Values(object? days, object? enabled) => new()
        {
            PackageId = provider.PackageId,
            Values = new Dictionary<string, object?>
            {
                [key] = days, ["activityHistory.enabled"] = enabled,
            },
        };
        try
        {
            Assert.Contains((await provider.GetDefinitionAsync()).Categories, category => category.Id == "activityHistory");
            foreach (object? invalid in new object?[] { null, 0, 3651, 5.5, long.MaxValue, "invalid" })
            {
                Assert.False((await provider.ValidateAsync(Values(invalid, true))).IsValid);
                await Assert.ThrowsAsync<InvalidOperationException>(() => provider.SaveAsync(Values(invalid, true)));
                Assert.Equal(original.RetentionDays, settings.Get().RetentionDays);
                Assert.Equal(original.Enabled, settings.Get().Enabled);
            }
            Assert.False((await provider.ValidateAsync(Values(180, "invalid"))).IsValid);
            await provider.SaveAsync(Values(180, true));
            var secondNode = new ActivityHistorySettings(host.Get<IKeyValueService>(), host.Get<IOptionsMonitor<ActivityHistoryOptions>>());
            Assert.True(secondNode.Get().Enabled);
            Assert.Equal(180, secondNode.Get().RetentionDays);
            Assert.Equal(180, (await provider.GetAsync()).Values[key]);
            await provider.SaveAsync(Values(180, false));
            Assert.False(secondNode.Get().Enabled);
        }
        finally { settings.Save(original); }
    }

    private static ActivityHistoryRow Row(Guid actor, Guid resource, DateTime date,
        string kind = "content", string eventType = "saved", Guid? thread = null) => new()
    {
        ActorKey = actor, ResourceKey = resource, ResourceType = kind, EventType = eventType, CreatedUtc = date, ThreadKey = thread,
    };
}
