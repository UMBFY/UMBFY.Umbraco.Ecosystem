using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.HubConfiguration;
using UMBFY.Umbraco.Shared.Configuration;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.HostTests;

[Collection(CollaborationHostCollection.Name)]
public sealed class EditReservationHostTests(CollaborationHost host)
{
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void Defaults_AreAdvisoryAndOptIn()
    {
        var options = new EditReservationOptions();
        Assert.False(options.Enabled);
        Assert.True(options.AutoRenew);
        Assert.Equal(30, options.DurationMinutes);
        Assert.False(new EditReservationOptions { DurationMinutes = 0 }.IsValid);
        Assert.False(new EditReservationOptions { DurationMinutes = 121 }.IsValid);
    }

    [Fact]
    public async Task HubPolicy_PersistsAndRejectsInvalidValues()
    {
        var provider = Assert.Single(host.Get<IEnumerable<IUmbfyPackageConfigurationProvider>>()
            .OfType<CollaborationConfigurationProvider>());
        var settings = host.Get<EditReservationSettings>();
        EditReservationOptions original = settings.Get();
        const string key = "editReservations.durationMinutes";
        UmbfyPackageConfigurationValue Values(object? duration, object? enabled) => new()
        {
            PackageId = provider.PackageId,
            Values = new Dictionary<string, object?>
            {
                [key] = duration, ["editReservations.enabled"] = enabled, ["editReservations.autoRenew"] = false,
            },
        };
        try
        {
            Assert.Contains((await provider.GetDefinitionAsync()).Categories, category => category.Id == "editReservations");
            foreach (object? invalid in new object?[] { null, 0, 121, 5.5, long.MaxValue, "invalid" })
            {
                Assert.False((await provider.ValidateAsync(Values(invalid, true))).IsValid);
                await Assert.ThrowsAsync<InvalidOperationException>(() => provider.SaveAsync(Values(invalid, true)));
            }
            Assert.False((await provider.ValidateAsync(Values(15, "invalid"))).IsValid);
            await provider.SaveAsync(Values(15, true));
            var reopened = new EditReservationSettings(host.Get<IKeyValueService>(), host.Get<IOptionsMonitor<EditReservationOptions>>());
            Assert.True(reopened.Get().Enabled);
            Assert.False(reopened.Get().AutoRenew);
            Assert.Equal(15, reopened.Get().DurationMinutes);
            Assert.Equal(15, (await provider.GetAsync()).Values[key]);
        }
        finally { settings.Save(original); }
    }

    [Fact]
    public async Task SharedDatabase_OnlyOneAcquisitionWins_AndStaleOperationsCannotChangeReplacement()
    {
        var clock = new TestClock();
        var first = new NPocoEditReservationStore(host.Get<IScopeProvider>(), clock);
        var second = new NPocoEditReservationStore(host.Get<IScopeProvider>(), clock);
        var owner = new DiscussionActor(Guid.NewGuid(), "Owner");
        var other = new DiscussionActor(Guid.NewGuid(), "Other");
        var admin = new DiscussionActor(Guid.NewGuid(), "Admin", true);
        var resource = new DiscussionResource("content", Guid.NewGuid());
        var english = new EditReservationScope(resource, "en-GB");
        var arabic = new EditReservationScope(resource, "ar-SA");

        bool[] wins = await Task.WhenAll(
            Task.Run(() => first.Change(english, owner, EditReservationAction.Acquire, null, 30)),
            Task.Run(() => second.Change(english, other, EditReservationAction.Acquire, null, 30)));
        Assert.Single(wins, won => won);
        EditReservation lease = Assert.IsType<EditReservation>(second.Get(new(resource, "EN-gb")));
        DiscussionActor winner = wins[0] ? owner : other;
        DiscussionActor loser = wins[0] ? other : owner;
        Assert.Equal(winner.Key, lease.OwnerKey);
        Assert.False(first.Change(english, loser, EditReservationAction.Renew, lease.ReservationId, 30));
        Assert.False(first.Change(english, loser, EditReservationAction.Release, lease.ReservationId, 30));
        Assert.False(first.Change(english, admin, EditReservationAction.Renew, lease.ReservationId, 30));
        Assert.True(second.Change(arabic, loser, EditReservationAction.Acquire, null, 30));

        clock.Now = clock.Now.AddMinutes(20);
        Assert.True(first.Change(english, winner, EditReservationAction.Renew, lease.ReservationId, 30));
        Assert.True(second.Get(english)!.ExpiresUtc > lease.ExpiresUtc);
        clock.Now = clock.Now.AddMinutes(31);
        Assert.Null(first.Get(english));
        Assert.True(second.Change(english, loser, EditReservationAction.Acquire, null, 30));
        EditReservation replacement = Assert.IsType<EditReservation>(first.Get(english));
        Assert.NotEqual(lease.ReservationId, replacement.ReservationId);
        Assert.False(first.Change(english, admin, EditReservationAction.Release, lease.ReservationId, 30));
        Assert.False(first.Change(english, winner, EditReservationAction.Renew, lease.ReservationId, 30));
        Assert.True(first.Change(english, admin, EditReservationAction.Release, replacement.ReservationId, 30));
        Assert.Null(second.Get(english));
        Assert.True(first.DeleteExpired(100) >= 1);
        Assert.Null(second.Get(arabic));
    }
}
