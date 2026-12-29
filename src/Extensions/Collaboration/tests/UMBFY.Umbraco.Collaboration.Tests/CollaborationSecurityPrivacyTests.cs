using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Realtime;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class CollaborationSecurityPrivacyTests
{
    [Fact]
    public void AllCollaborationControllersAndHubs_RequireBackofficeAuthorization_AndRejectAnonymousOverrides()
    {
        Type[] endpoints = typeof(CollaborationHub).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && (typeof(ControllerBase).IsAssignableFrom(type) || typeof(Microsoft.AspNetCore.SignalR.Hub).IsAssignableFrom(type)))
            .ToArray();

        Assert.Contains(typeof(CollaborationHub), endpoints);
        Assert.Contains(typeof(DiscussionsController), endpoints);
        Assert.Contains(typeof(DiscussionInboxController), endpoints);
        Assert.Contains(typeof(DiscussionNotificationPreferencesController), endpoints);
        foreach (Type endpoint in endpoints)
        {
            Assert.Contains(endpoint.GetCustomAttributes<AuthorizeAttribute>(inherit: true),
                attribute => attribute.Policy == "BackOfficeAccess");
            Assert.False(endpoint.IsDefined(typeof(AllowAnonymousAttribute), inherit: true), endpoint.FullName);
            foreach (MethodInfo method in endpoint.GetMethods(BindingFlags.Public | BindingFlags.Instance))
                Assert.False(method.IsDefined(typeof(AllowAnonymousAttribute), inherit: true), $"{endpoint.Name}.{method.Name}");
        }
    }

    [Fact]
    public void DisplayName_Sanitize_Rejects_Email_Fallback()
    {
        Assert.Equal(CollaborationDisplayName.NeutralFallback, CollaborationDisplayName.Sanitize("user@example.com"));
        Assert.Equal("Sarah", CollaborationDisplayName.Sanitize("Sarah"));
        Assert.Equal(CollaborationDisplayName.NeutralFallback, CollaborationDisplayName.Sanitize(" "));
    }

    [Fact]
    public void PresenceUserDto_Never_Includes_Connection_Or_Session_Ids()
    {
        UserPresence presence = new(
            new CollaborationUser(Guid.NewGuid().ToString("D"), "Sarah"),
            UserPresenceState.Online,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            activeSessionCount: 1);

        PresenceUserDto dto = PresenceUserDto.From(presence);
        string json = System.Text.Json.JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("ConnectionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", dto.DisplayName, StringComparison.Ordinal);
    }

    [Fact]
    public void ResourceDto_Respects_ShowResourceNames_Privacy()
    {
        CollaborationResource resource = new(CollaborationResourceType.Content, Guid.NewGuid().ToString("D"));
        ResolvedResourcePresence resolved = new(resource, "About Us");

        ResourcePresenceSnapshotDto shown = ResourcePresenceSnapshotDto.From(
            new ResourcePresenceSnapshot(resolved, Array.Empty<ResourcePresenceUser>(), DateTimeOffset.UtcNow),
            new CollaborationPrivacyOptions { ShowResourceNames = true });
        ResourcePresenceSnapshotDto hidden = ResourcePresenceSnapshotDto.From(
            new ResourcePresenceSnapshot(resolved, Array.Empty<ResourcePresenceUser>(), DateTimeOffset.UtcNow),
            new CollaborationPrivacyOptions { ShowResourceNames = false });

        Assert.Equal("About Us", shown.Resource.DisplayName);
        Assert.Equal("Content", hidden.Resource.DisplayName);
    }

  [Fact]
  public void HubThrottle_Blocks_Burst_But_Allows_Spacing()
  {
        ManualTimeProvider time = new(DateTimeOffset.Parse("2026-08-26T12:00:00Z"));
        CollaborationHubThrottle throttle = new(time);

        Assert.True(throttle.TryAllow("c1", "Heartbeat", TimeSpan.FromSeconds(5)));
        Assert.False(throttle.TryAllow("c1", "Heartbeat", TimeSpan.FromSeconds(5)));
        time.Advance(TimeSpan.FromSeconds(5));
        Assert.True(throttle.TryAllow("c1", "Heartbeat", TimeSpan.FromSeconds(5)));
        Assert.True(throttle.TryAllow("c2", "Heartbeat", TimeSpan.FromSeconds(5)));
  }

    [Fact]
    public async Task EditingAwareness_TryGetSessionActivity_ReflectsCurrentState()
    {
        InMemoryPresenceStore store = new();
        CollaborationResourceResolver resolver = new();
        EditingAwarenessService awareness = new(store, resolver);
        CollaborationUser user = new(Guid.NewGuid().ToString("D"), "Editor");
        string connectionId = "conn-activity";
        DateTimeOffset now = DateTimeOffset.Parse("2026-09-04T12:00:00Z");
        CollaborationResource resource = new(CollaborationResourceType.Content, Guid.NewGuid().ToString("D"));

        PresenceSession session = new(
            Guid.NewGuid().ToString("N"),
            user,
            connectionId,
            now,
            now,
            now,
            isActive: true);
        session.SetCurrentResource(new ResolvedResourcePresence(resource, "About"));
        await store.UpsertSessionAsync(session);

        Assert.Equal(ResourceActivity.Viewing, awareness.TryGetSessionActivity(connectionId));
        await awareness.SetActivityAsync(connectionId, ResourceActivity.Editing);
        Assert.Equal(ResourceActivity.Editing, awareness.TryGetSessionActivity(connectionId));
    }

    [Fact]
    public async Task DenyAll_Authorization_Service_Is_Fail_Closed()
    {
        ICollaborationResourceAuthorizationService auth = new DenyAllResourceAuthorization();
        CollaborationResource resource = new(CollaborationResourceType.Content, Guid.NewGuid().ToString("D"));
        Assert.False(await auth.CanAccessAsync(Guid.NewGuid().ToString("D"), resource));
    }

    [Fact]
    public async Task Resource_Scoped_Recipients_Exclude_Unrelated_Connections()
    {
        InMemoryPresenceStore store = new();
        PresenceOptions presenceOptions = new();
        ManualTimeProvider time = new(DateTimeOffset.Parse("2026-08-26T12:00:00Z"));
        PresenceService presence = new(store, Options.Create(presenceOptions), time);
        ResourcePresenceService resources = new(store, new CollaborationResourceResolver(), time);

        await presence.RegisterSessionAsync(new CollaborationConnectionContext("on-resource", "user-a", "A"));
        await presence.RegisterSessionAsync(new CollaborationConnectionContext("other", "user-b", "B"));

        Guid id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        await resources.SetSessionResourceAsync(
            "on-resource",
            new ResourcePresenceClaim { ResourceType = "content", ResourceId = id.ToString("D") });

        IReadOnlyList<PresenceSession> onResource = await store.GetSessionsForResourceAsync($"content:{id:D}");
        Assert.Contains(onResource, s => s.ConnectionId == "on-resource");
        Assert.DoesNotContain(onResource, s => s.ConnectionId == "other");
    }

    [Fact]
    public void InputLimits_Are_Centralized()
    {
        Assert.Equal(128, CollaborationInputLimits.MaxClaimedUserKeyLength);
        Assert.Equal(64, CollaborationInputLimits.MaxResourceIdLength);
        Assert.Equal(ResourceRevision.MaxValueLength, CollaborationInputLimits.MaxRevisionTokenLength);
    }

    private sealed class DenyAllResourceAuthorization : ICollaborationResourceAuthorizationService
    {
        public Task<bool> CanAccessAsync(
            string userKey,
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }
}
