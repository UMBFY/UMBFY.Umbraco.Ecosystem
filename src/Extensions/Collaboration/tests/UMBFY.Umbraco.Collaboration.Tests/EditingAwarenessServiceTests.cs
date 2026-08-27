using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using UMBFY.Umbraco.Collaboration.Services;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class EditingAwarenessServiceTests
{
    private static readonly Guid ContentId = Guid.Parse("15f00000-0000-0000-0000-000000000001");
    private static readonly Guid OtherContentId = Guid.Parse("15f00000-0000-0000-0000-000000000099");
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T14:00:00Z");

    private static (
        PresenceService Presence,
        ResourcePresenceService Resources,
        EditingAwarenessService Editing,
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
        EditingAwarenessService editing = new(store, resolver, time);
        return (presence, resources, editing, store, time, options);
    }

    private static CollaborationConnectionContext Conn(string connectionId, string userKey, string name) =>
        new(connectionId, userKey, name);

    private static ResourcePresenceClaim ContentClaim(Guid? id = null) =>
        new()
        {
            ResourceType = "content",
            ResourceId = (id ?? ContentId).ToString("D"),
        };

    [Fact]
    public async Task Entering_Resource_Defaults_To_Viewing()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        ResourceCollaborator sarah = Assert.Single(snapshot.Collaborators);
        Assert.Equal(ResourceActivity.Viewing, sarah.Activity);
        Assert.False(sarah.HasUnsavedChanges);
        Assert.Equal("Online", sarah.Status);
    }

    [Fact]
    public async Task Viewing_To_Editing_To_Unsaved_Broadcasts_Only_On_Aggregated_Change()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());

        EditingAwarenessMutationResult editingResult = await editing.SetActivityAsync("c1", ResourceActivity.Editing);
        Assert.True(editingResult.Accepted);
        Assert.NotNull(editingResult.Change);
        Assert.Equal(ResourceActivity.Editing, editingResult.Change!.Activity);

        EditingAwarenessMutationResult duplicate = await editing.SetActivityAsync("c1", ResourceActivity.Editing);
        Assert.True(duplicate.Accepted);
        Assert.Null(duplicate.Change);

        EditingAwarenessMutationResult unsaved = await editing.SetActivityAsync("c1", ResourceActivity.UnsavedChanges);
        Assert.True(unsaved.Accepted);
        Assert.NotNull(unsaved.Change);
        Assert.Equal(ResourceActivity.UnsavedChanges, unsaved.Change!.Activity);
        Assert.True(unsaved.Change.HasUnsavedChanges);
    }

    [Fact]
    public async Task Clean_State_After_Unsaved_Returns_To_Editing()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await editing.SetActivityAsync("c1", ResourceActivity.UnsavedChanges);

        EditingAwarenessMutationResult clean = await editing.SetActivityAsync("c1", ResourceActivity.Editing);
        Assert.True(clean.Accepted);
        Assert.NotNull(clean.Change);
        Assert.Equal(ResourceActivity.Editing, clean.Change!.Activity);
        Assert.False(clean.Change.HasUnsavedChanges);
    }

    [Fact]
    public async Task Activity_Without_Current_Resource_Is_Rejected()
    {
        (PresenceService presence, _, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));

        EditingAwarenessMutationResult result = await editing.SetActivityAsync("c1", ResourceActivity.Editing);
        Assert.True(result.SessionFound);
        Assert.False(result.Accepted);
        Assert.Contains("resource", result.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Same_User_Different_Tabs_Have_Independent_States_And_Strongest_Aggregation()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("tab-a", "u1", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await resources.SetSessionResourceAsync("tab-b", ContentClaim(OtherContentId));

        await editing.SetActivityAsync("tab-a", ResourceActivity.UnsavedChanges);
        await editing.SetActivityAsync("tab-b", ResourceActivity.Viewing);

        ResourceAwarenessSnapshot aboutUs = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.Equal(ResourceActivity.UnsavedChanges, Assert.Single(aboutUs.Collaborators).Activity);

        ResourceAwarenessSnapshot contact = await editing.GetResourceAwarenessAsync($"content:{OtherContentId:D}");
        Assert.Equal(ResourceActivity.Viewing, Assert.Single(contact.Collaborators).Activity);

        await resources.SetSessionResourceAsync("tab-b", ContentClaim());
        await editing.SetActivityAsync("tab-b", ResourceActivity.Viewing);

        ResourceAwarenessSnapshot dual = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        ResourceCollaborator sarah = Assert.Single(dual.Collaborators);
        Assert.Equal(ResourceActivity.UnsavedChanges, sarah.Activity);
        Assert.Equal(2, sarah.SessionCount);
    }

    [Fact]
    public async Task Closing_Strongest_Tab_Falls_Back_To_Remaining_Session()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("tab-a", "u1", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await resources.SetSessionResourceAsync("tab-b", ContentClaim());
        await editing.SetActivityAsync("tab-a", ResourceActivity.Viewing);
        await editing.SetActivityAsync("tab-b", ResourceActivity.UnsavedChanges);

        IReadOnlyList<ResourceActivityChange> leave = editing.PreviewLeaveChanges("tab-b");
        ResourceActivityChange change = Assert.Single(leave);
        Assert.Equal(ResourceActivityChangeKind.ActivityChanged, change.Kind);
        Assert.Equal(ResourceActivity.Viewing, change.Activity);

        await resources.ClearSessionResourceAsync("tab-b");
        await presence.DisconnectSessionAsync("tab-b");

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.Equal(ResourceActivity.Viewing, Assert.Single(snapshot.Collaborators).Activity);
    }

    [Fact]
    public async Task Multiple_Users_Are_Independent_And_Disconnect_Is_Isolated()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, InMemoryPresenceStore store, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("s1", "u1", "Sarah"));
        await presence.RegisterSessionAsync(Conn("j1", "u2", "John"));
        await presence.RegisterSessionAsync(Conn("a1", "u3", "Ahmed"));
        await resources.SetSessionResourceAsync("s1", ContentClaim());
        await resources.SetSessionResourceAsync("j1", ContentClaim());
        await resources.SetSessionResourceAsync("a1", ContentClaim());

        await editing.SetActivityAsync("s1", ResourceActivity.UnsavedChanges);
        await editing.SetActivityAsync("j1", ResourceActivity.Editing);
        await editing.SetActivityAsync("a1", ResourceActivity.Viewing);

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.Equal(3, snapshot.Collaborators.Count);
        Assert.Contains(snapshot.Collaborators, c => c.User.DisplayName == "Sarah" && c.Activity == ResourceActivity.UnsavedChanges);
        Assert.Contains(snapshot.Collaborators, c => c.User.DisplayName == "John" && c.Activity == ResourceActivity.Editing);
        Assert.Contains(snapshot.Collaborators, c => c.User.DisplayName == "Ahmed" && c.Activity == ResourceActivity.Viewing);

        PresenceSession sarahSession = (await store.FindByConnectionIdAsync("s1"))!;
        IReadOnlyList<ResourceActivityChange> leave = editing.PreviewLeaveChanges("s1");
        Assert.Contains(leave, c => c.Kind == ResourceActivityChangeKind.ActivityCleared && c.User.DisplayName == "Sarah");

        await resources.ClearSessionResourceAsync("s1");
        await presence.DisconnectSessionAsync("s1");
        _ = sarahSession;

        snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.DoesNotContain(snapshot.Collaborators, c => c.User.DisplayName == "Sarah");
        Assert.Equal(2, snapshot.Collaborators.Count);
        Assert.Contains(snapshot.Collaborators, c => c.User.DisplayName == "John");
        Assert.Contains(snapshot.Collaborators, c => c.User.DisplayName == "Ahmed");
    }

    [Fact]
    public async Task Navigation_Clears_Editing_State_Via_Resource_Reset()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, InMemoryPresenceStore store, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await editing.SetActivityAsync("c1", ResourceActivity.UnsavedChanges);

        IReadOnlyList<ResourceActivityChange> leave =
            editing.PreviewResourceTransition("c1", $"content:{OtherContentId:D}");
        Assert.Single(leave);

        await resources.SetSessionResourceAsync("c1", ContentClaim(OtherContentId));
        PresenceSession session = (await store.FindByConnectionIdAsync("c1"))!;
        Assert.Equal(ResourceActivity.Viewing, session.ResourceActivity);
    }

    [Fact]
    public async Task Expiry_Clears_Editing_Awareness()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, ManualTimeProvider time, PresenceOptions options) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await editing.SetActivityAsync("c1", ResourceActivity.Editing);

        time.Advance(options.SessionExpiresAfter + TimeSpan.FromSeconds(1));
        PresenceExpiryResult expiry = await presence.ExpireStaleSessionsAsync();
        Assert.NotEmpty(expiry.RemovedSessions);

        IReadOnlyList<ResourceActivityChange> activityChanges =
            editing.CreateActivityClearChanges(expiry.RemovedSessions);
        Assert.Contains(activityChanges, c => c.Kind == ResourceActivityChangeKind.ActivityCleared);

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.Empty(snapshot.Collaborators);
    }

    [Fact]
    public void Strongest_Precedence_Is_Unsaved_Then_Editing_Then_Viewing()
    {
        Assert.Equal(
            ResourceActivity.UnsavedChanges,
            EditingAwarenessService.Strongest(
            [
                ResourceActivity.Viewing,
                ResourceActivity.Editing,
                ResourceActivity.UnsavedChanges,
            ]));
        Assert.Equal(
            ResourceActivity.Editing,
            EditingAwarenessService.Strongest([ResourceActivity.Viewing, ResourceActivity.Editing]));
    }

    [Fact]
    public async Task Concurrent_Activity_Updates_Are_Safe()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await presence.RegisterSessionAsync(Conn("c2", "u2", "John"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await resources.SetSessionResourceAsync("c2", ContentClaim());

        await Task.WhenAll(
            editing.SetActivityAsync("c1", ResourceActivity.Editing),
            editing.SetActivityAsync("c2", ResourceActivity.UnsavedChanges),
            editing.SetActivityAsync("c1", ResourceActivity.UnsavedChanges),
            editing.SetActivityAsync("c2", ResourceActivity.Editing));

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Assert.Equal(2, snapshot.Collaborators.Count);
    }

    [Fact]
    public void SetActivityRequest_Rejects_Oversized_And_Invalid_Activity()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Realtime.SetActivityRequest.Validate(new Realtime.SetActivityRequest
            {
                Activity = new string('x', 33),
            }));

        Realtime.SetActivityRequest invalid = new() { Activity = "Saving" };
        Assert.False(invalid.TryParseActivity(out _));

        Realtime.SetActivityRequest valid = new() { Activity = "UnsavedChanges" };
        Assert.True(valid.TryParseActivity(out ResourceActivity activity));
        Assert.Equal(ResourceActivity.UnsavedChanges, activity);
    }

    [Fact]
    public async Task ResourceCollaborator_Dto_Omits_Connection_And_Content_Values()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, _, _, _) = CreateSut();
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Sarah"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await editing.SetActivityAsync("c1", ResourceActivity.Editing);

        ResourceAwarenessSnapshot snapshot = await editing.GetResourceAwarenessAsync($"content:{ContentId:D}");
        Realtime.ResourceAwarenessSnapshotDto dto = Realtime.ResourceAwarenessSnapshotDto.From(snapshot);
        string json = System.Text.Json.JsonSerializer.Serialize(dto);

        Assert.DoesNotContain("ConnectionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("PresenceSessionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("body", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Editing", json, StringComparison.Ordinal);
    }
}
