using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ResourcePresenceServiceTests
{
    private static readonly Guid ContentId = Guid.Parse("15f00000-0000-0000-0000-000000000001");
    private static readonly Guid MediaId = Guid.Parse("a1900000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T13:00:00Z");

    private static (
        PresenceService Presence,
        ResourcePresenceService Resources,
        InMemoryPresenceStore Store,
        ManualTimeProvider Time,
        PresenceOptions Options) CreateSut()
    {
        PresenceOptions options = new();
        ManualTimeProvider time = new(Start);
        InMemoryPresenceStore store = new();
        CollaborationResourceResolver resolver = new();
        PresenceService presence = new(store, Options.Create(options), time);
        ResourcePresenceService resources = new(store, resolver, time);
        return (presence, resources, store, time, options);
    }

    private static CollaborationConnectionContext Conn(string connectionId, string userKey, string name) =>
        new(connectionId, userKey, name);

    private static ResourcePresenceClaim ContentClaim(Guid? id = null, string? name = null) =>
        new()
        {
            ResourceType = "content",
            ResourceId = (id ?? ContentId).ToString("D"),
            ClaimedDisplayName = name,
        };

    private static ResourcePresenceClaim MediaClaim(Guid? id = null) =>
        new()
        {
            ResourceType = "media",
            ResourceId = (id ?? MediaId).ToString("D"),
        };

    [Fact]
    public void Resolver_Accepts_Content_And_Media_Guids_And_Normalizes()
    {
        CollaborationResourceResolver resolver = new();
        ResourceResolutionResult content = resolver.ResolveClaim(ContentClaim());
        Assert.True(content.Success);
        Assert.Equal($"content:{ContentId:D}", content.Resource!.ResourceKey);

        ResourceResolutionResult media = resolver.ResolveClaim(MediaClaim());
        Assert.True(media.Success);
        Assert.Equal($"media:{MediaId:D}", media.Resource!.ResourceKey);

        Assert.Equal(
            content.Resource.ResourceKey,
            resolver.ResolveClaim(new ResourcePresenceClaim
            {
                ResourceType = "CONTENT",
                ResourceId = ContentId.ToString("N"),
            }).Resource!.ResourceKey);
    }

    [Fact]
    public void Resolver_Rejects_Invalid_And_Unsupported()
    {
        CollaborationResourceResolver resolver = new();
        Assert.False(resolver.ResolveClaim(new ResourcePresenceClaim
        {
            ResourceType = "content",
            ResourceId = "not-a-guid",
        }).Success);

        Assert.False(resolver.ResolveClaim(new ResourcePresenceClaim
        {
            ResourceType = "forms",
            ResourceId = ContentId.ToString("D"),
        }).Success);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            ResourcePresenceClaim.ValidateBounds(new ResourcePresenceClaim
            {
                ResourceType = new string('x', 64),
                ResourceId = ContentId.ToString("D"),
            }));
    }

    [Fact]
    public void Resolver_Ignores_Claimed_Display_Name()
    {
        CollaborationResourceResolver resolver = new();
        ResourceResolutionResult result = resolver.ResolveClaim(ContentClaim(name: "Injected Evil"));
        Assert.True(result.Success);
        Assert.Null(result.Resource!.DisplayName);
        Assert.Equal("Content", result.Resource.SafeLabel);
    }

    [Fact]
    public async Task Session_Enters_Changes_And_Clears_Resource()
    {
        (PresenceService presence, ResourcePresenceService resources, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "sarah", "Sarah"));

        ResourcePresenceMutationResult enter = await resources.SetSessionResourceAsync("c1", ContentClaim());
        Assert.True(enter.Accepted);
        Assert.Contains(enter.Changes, c => c.Kind == ResourcePresenceChangeKind.UserEnteredResource);
        Assert.Single(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));

        ResourcePresenceMutationResult same = await resources.SetSessionResourceAsync("c1", ContentClaim());
        Assert.Empty(same.Changes);

        ResourcePresenceMutationResult move = await resources.SetSessionResourceAsync("c1", MediaClaim());
        Assert.Contains(move.Changes, c => c.Kind == ResourcePresenceChangeKind.UserLeftResource);
        Assert.Contains(move.Changes, c => c.Kind == ResourcePresenceChangeKind.UserEnteredResource);
        Assert.Empty(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));
        Assert.Single(await resources.GetUsersForResourceAsync($"media:{MediaId:D}"));

        ResourcePresenceMutationResult clear = await resources.ClearSessionResourceAsync("c1");
        Assert.Contains(clear.Changes, c => c.Kind == ResourcePresenceChangeKind.UserLeftResource);
        Assert.Empty(await resources.GetUsersForResourceAsync($"media:{MediaId:D}"));

        Assert.Empty((await resources.ClearSessionResourceAsync("c1")).Changes);
    }

    [Fact]
    public async Task Multiple_Tabs_Different_Resources_And_Same_Resource_Dedup()
    {
        (PresenceService presence, ResourcePresenceService resources, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("tab-a", "sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "sarah", "Sarah"));

        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await resources.SetSessionResourceAsync("tab-b", MediaClaim());

        Assert.Single(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));
        Assert.Single(await resources.GetUsersForResourceAsync($"media:{MediaId:D}"));
        Assert.Equal(2, (await presence.GetUserPresenceAsync("sarah"))!.ActiveSessionCount);

        ResourcePresenceMutationResult secondSame = await resources.SetSessionResourceAsync(
            "tab-b",
            ContentClaim());
        // Leaving media + already on content via tab-a → leave media, no enter spam for content
        Assert.Contains(secondSame.Changes, c => c.Kind == ResourcePresenceChangeKind.UserLeftResource);
        Assert.DoesNotContain(secondSame.Changes, c => c.Kind == ResourcePresenceChangeKind.UserEnteredResource);

        IReadOnlyList<ResourcePresenceUser> onContent =
            await resources.GetUsersForResourceAsync($"content:{ContentId:D}");
        Assert.Single(onContent);
        Assert.Equal(2, onContent[0].SessionCount);

        await resources.ClearSessionResourceAsync("tab-a");
        Assert.Single(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));
        Assert.Equal(2, (await presence.GetUserPresenceAsync("sarah"))!.ActiveSessionCount);

        await presence.DisconnectSessionAsync("tab-a");
        Assert.Single(await presence.GetOnlineUsersAsync());
        Assert.Single(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));
    }

    [Fact]
    public async Task Multiple_Users_And_Isolation()
    {
        (PresenceService presence, ResourcePresenceService resources, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("s1", "sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("j1", "john", "John"));

        await resources.SetSessionResourceAsync("s1", ContentClaim());
        await resources.SetSessionResourceAsync("j1", ContentClaim());
        Assert.Equal(2, (await resources.GetUsersForResourceAsync($"content:{ContentId:D}")).Count);

        await resources.ClearSessionResourceAsync("s1");
        IReadOnlyList<ResourcePresenceUser> remaining =
            await resources.GetUsersForResourceAsync($"content:{ContentId:D}");
        Assert.Single(remaining);
        Assert.Equal("john", remaining[0].User.Id);
    }

    [Fact]
    public async Task Disconnect_And_Expiry_Clear_Resource()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ManualTimeProvider time, PresenceOptions options) =
            CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "sarah", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());

        await resources.ClearSessionResourceAsync("c1");
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await presence.DisconnectSessionAsync("c1");
        // Disconnect does not auto-clear store resource index if Clear wasn't called —
        // hub clears first. Simulate hub order:
        await presence.RegisterSessionAsync(Conn("c2", "sarah", "Sarah"));
        await resources.SetSessionResourceAsync("c2", ContentClaim());
        ResourcePresenceMutationResult cleared = await resources.ClearSessionResourceAsync("c2");
        Assert.Contains(cleared.Changes, c => c.Kind == ResourcePresenceChangeKind.UserLeftResource);
        await presence.DisconnectSessionAsync("c2");
        Assert.Empty(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));

        await presence.RegisterSessionAsync(Conn("c3", "sarah", "Sarah"));
        await resources.SetSessionResourceAsync("c3", ContentClaim());
        time.Advance(options.SessionExpiresAfter + TimeSpan.FromSeconds(1));
        PresenceExpiryResult expiry = await presence.ExpireStaleSessionsAsync();
        IReadOnlyList<ResourcePresenceChange> leaves = resources.CreateLeaveChanges(expiry.RemovedSessions);
        Assert.Contains(leaves, c => c.Kind == ResourcePresenceChangeKind.UserLeftResource);
        Assert.Empty(await resources.GetUsersForResourceAsync($"content:{ContentId:D}"));
    }

    [Fact]
    public async Task Concurrent_Resource_Updates_Are_Safe()
    {
        (PresenceService presence, ResourcePresenceService resources, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("c2", "john", "John"));

        Task[] tasks = Enumerable.Range(0, 20)
            .Select(i => i % 2 == 0
                ? resources.SetSessionResourceAsync("c1", ContentClaim())
                : resources.SetSessionResourceAsync("c2", MediaClaim()))
            .Cast<Task>()
            .Concat(Enumerable.Range(0, 10).Select(_ => resources.ClearSessionResourceAsync("c1")))
            .ToArray();

        await Task.WhenAll(tasks);
        Assert.NotNull(await presence.GetUserPresenceAsync("sarah"));
        Assert.NotNull(await presence.GetUserPresenceAsync("john"));
    }

    [Fact]
    public void Resource_Name_Is_Not_Part_Of_Canonical_Identity()
    {
        CollaborationResource a = new(CollaborationResourceType.Content, ContentId.ToString("D"));
        ResolvedResourcePresence named = new(a, "About Us");
        ResolvedResourcePresence renamed = new(a, "About Us Renamed");
        Assert.Equal(named.ResourceKey, renamed.ResourceKey);
    }
}
