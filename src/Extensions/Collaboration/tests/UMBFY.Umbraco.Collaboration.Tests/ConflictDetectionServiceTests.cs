using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Changes;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Conflicts;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ConflictDetectionServiceTests
{
    private static readonly Guid ContentId = Guid.Parse("16000000-0000-0000-0000-000000000001");
    private static readonly Guid MediaId = Guid.Parse("16000000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T17:00:00Z");

    private sealed class MutableRevisionResolver : ICollaborationResourceRevisionResolver
    {
        public ResourceRevision? Current { get; set; } = ResourceRevision.Create("125");

        public Task<ResourceRevision?> TryResolveAsync(
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
    }

    private static (
        PresenceService Presence,
        ResourcePresenceService Resources,
        EditingAwarenessService Editing,
        ConflictDetectionService Conflicts,
        MutableRevisionResolver Revisions,
        InMemoryPresenceStore Store) CreateSut()
    {
        PresenceOptions options = new();
        ManualTimeProvider time = new(Start);
        InMemoryPresenceStore store = new();
        Services.CollaborationResourceResolver resolver = new();
        MutableRevisionResolver revisions = new();
        PresenceService presence = new(store, Options.Create(options), time);
        ResourcePresenceService resources = new(store, resolver, time);
        EditingAwarenessService editing = new(store, resolver, time);
        ConflictDetectionService conflicts = new(
            store,
            revisions,
            NullLogger<ConflictDetectionService>.Instance,
            time);
        return (presence, resources, editing, conflicts, revisions, store);
    }

    private static CollaborationConnectionContext Conn(string id, string user, string name) =>
        new(id, user, name);

    private static ResourcePresenceClaim ContentClaim() =>
        new() { ResourceType = "content", ResourceId = ContentId.ToString("D") };

    private static ResourcePresenceClaim MediaClaim() =>
        new() { ResourceType = "media", ResourceId = MediaId.ToString("D") };

    private static CollaborationResource ContentResource() =>
        new(CollaborationResourceType.Content, ContentId.ToString("D"));

    [Fact]
    public void ResourceRevision_Equality_Works_And_Invalid_Is_Not_Fabricated()
    {
        ResourceRevision a = ResourceRevision.Create("125");
        ResourceRevision b = ResourceRevision.Create("125");
        ResourceRevision c = ResourceRevision.Create("126");
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.Null(ResourceRevision.TryCreate(null));
        Assert.Null(ResourceRevision.TryCreate(" "));
        Assert.Null(ResourceRevision.TryCreate(new string('x', ResourceRevision.MaxValueLength + 1)));
    }

    [Fact]
    public void UmbracoRevision_DetectsInPlaceDraftSaveAndRetainsOpaqueEquality()
    {
        DateTime saved = new(2026, 12, 27, 13, 0, 0, DateTimeKind.Utc);
        ResourceRevision? first = Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(125, saved);
        ResourceRevision? same = Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(125, saved);
        ResourceRevision? updated = Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(125, saved.AddSeconds(1));
        ResourceRevision? nextVersion = Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(126, saved);

        Assert.NotNull(first);
        Assert.Equal(first, same);
        Assert.NotEqual(first, updated);
        Assert.NotEqual(first, nextVersion);
        Assert.Null(Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(0, saved));
        Assert.Null(Services.UmbracoCollaborationResourceRevisionResolver.FromUmbracoVersion(125, default));
    }

    [Fact]
    public async Task CaptureBaseline_Is_Server_Owned_And_Client_Cannot_Choose()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        ConflictMutationResult captured = await conflicts.CaptureBaselineAsync("sarah");
        Assert.True(captured.Accepted);
        Assert.Equal("125", captured.State!.BaselineRevision);
        Assert.Equal(ConflictState.None, captured.State.State);
        Assert.True(captured.State.DetectionAvailable);

        PresenceSession session = (await store.FindByConnectionIdAsync("sarah"))!;
        Assert.Equal(ResourceRevision.Create("125"), session.BaselineRevision);
    }

    [Fact]
    public async Task CaptureBaseline_Fails_Safely_When_Revision_Unavailable()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = null;
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        ConflictMutationResult captured = await conflicts.CaptureBaselineAsync("sarah");
        Assert.True(captured.Accepted);
        Assert.False(captured.State!.DetectionAvailable);
        Assert.Null(captured.State.BaselineRevision);
        Assert.Equal(ConflictState.None, captured.State.State);
    }

    [Fact]
    public async Task Content_And_Media_Revision_Capture_Works()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("42");
        await presence.RegisterSessionAsync(Conn("c1", "u1", "Editor"));
        await presence.RegisterSessionAsync(Conn("m1", "u1", "Editor"));
        await resources.SetSessionResourceAsync("c1", ContentClaim());
        await resources.SetSessionResourceAsync("m1", MediaClaim());

        Assert.Equal("42", (await conflicts.CaptureBaselineAsync("c1")).State!.BaselineRevision);
        Assert.Equal("42", (await conflicts.CaptureBaselineAsync("m1")).State!.BaselineRevision);
    }

    [Fact]
    public async Task Clean_Remote_Change_Is_RemoteChangeAvailable_Dirty_Is_ConflictRisk()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("clean", "u-clean", "Clean"));
        await presence.RegisterSessionAsync(Conn("dirty", "u-dirty", "Dirty"));
        await resources.SetSessionResourceAsync("clean", ContentClaim());
        await resources.SetSessionResourceAsync("dirty", ContentClaim());
        await conflicts.CaptureBaselineAsync("clean");
        await conflicts.CaptureBaselineAsync("dirty");
        await editing.SetActivityAsync("dirty", ResourceActivity.UnsavedChanges);

        revisions.Current = ResourceRevision.Create("126");
        IReadOnlyList<SessionConflictChange> changes =
            await conflicts.EvaluateRemoteChangeAsync(ContentResource(), ResourceRevision.Create("126"));

        SessionConflictChange clean = Assert.Single(changes, c => c.ConnectionId == "clean");
        SessionConflictChange dirty = Assert.Single(changes, c => c.ConnectionId == "dirty");
        Assert.Equal(ConflictState.RemoteChangeAvailable, clean.State.State);
        Assert.Equal(ConflictState.ConflictRisk, dirty.State.State);
        Assert.Equal("125", clean.State.BaselineRevision);
        Assert.Equal("126", clean.State.LatestRevision);
    }

    [Fact]
    public async Task Multiple_Remote_Changes_Stay_Stale_Against_Latest()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await conflicts.CaptureBaselineAsync("sarah");

        revisions.Current = ResourceRevision.Create("126");
        await conflicts.EvaluateRemoteChangeAsync(ContentResource());
        revisions.Current = ResourceRevision.Create("127");
        await conflicts.EvaluateRemoteChangeAsync(ContentResource(), ResourceRevision.Create("126"));

        PresenceSession session = (await store.FindByConnectionIdAsync("sarah"))!;
        Assert.Equal(ConflictState.RemoteChangeAvailable, session.ConflictState);
        Assert.Equal("125", session.BaselineRevision!.Value);
        Assert.Equal("127", session.LastKnownLatestRevision!.Value);

        // Resolving against 126 must not falsely clear — RefreshBaseline re-resolves latest 127.
        ConflictMutationResult refresh = await conflicts.RefreshBaselineAsync("sarah");
        Assert.Equal("127", refresh.State!.BaselineRevision);
        Assert.Equal(ConflictState.None, refresh.State.State);
    }

    [Fact]
    public async Task Multiple_Tabs_Remain_Independent()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("tab-a", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await conflicts.CaptureBaselineAsync("tab-a");
        await editing.SetActivityAsync("tab-a", ResourceActivity.UnsavedChanges);

        revisions.Current = ResourceRevision.Create("126");
        await resources.SetSessionResourceAsync("tab-b", ContentClaim());
        await conflicts.CaptureBaselineAsync("tab-b");

        revisions.Current = ResourceRevision.Create("127");
        IReadOnlyList<SessionConflictChange> changes = await conflicts.EvaluateRemoteChangeAsync(ContentResource());

        Assert.Equal(ConflictState.ConflictRisk, Assert.Single(changes, c => c.ConnectionId == "tab-a").State.State);
        Assert.Equal(ConflictState.RemoteChangeAvailable, Assert.Single(changes, c => c.ConnectionId == "tab-b").State.State);

        await conflicts.RefreshBaselineAsync("tab-b");
        SessionConflictState? a = await conflicts.GetConflictStateAsync("tab-a");
        SessionConflictState? b = await conflicts.GetConflictStateAsync("tab-b");
        Assert.Equal(ConflictState.ConflictRisk, a!.State);
        Assert.Equal(ConflictState.None, b!.State);
        Assert.Equal("125", a.BaselineRevision);
        Assert.Equal("127", b.BaselineRevision);
    }

    [Fact]
    public async Task Own_Save_Does_Not_Guess_Session_Baseline_Without_Explicit_Refresh()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("tab-a", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await resources.SetSessionResourceAsync("tab-b", ContentClaim());
        await conflicts.CaptureBaselineAsync("tab-a");
        await conflicts.CaptureBaselineAsync("tab-b");

        revisions.Current = ResourceRevision.Create("126");
        await conflicts.EvaluateRemoteChangeAsync(ContentResource());

        Assert.Equal("125", (await conflicts.GetConflictStateAsync("tab-a"))!.BaselineRevision);
        Assert.Equal("125", (await conflicts.GetConflictStateAsync("tab-b"))!.BaselineRevision);

        // Only the correlated/owning session may explicitly refresh after successful save/reload.
        await conflicts.RefreshBaselineAsync("tab-a");
        Assert.Equal("126", (await conflicts.GetConflictStateAsync("tab-a"))!.BaselineRevision);
        Assert.Equal("125", (await conflicts.GetConflictStateAsync("tab-b"))!.BaselineRevision);
        Assert.Equal(ConflictState.RemoteChangeAvailable, (await conflicts.GetConflictStateAsync("tab-b"))!.State);
    }

    [Fact]
    public async Task Dirty_State_Change_After_Remote_Event_Recalculates()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await conflicts.CaptureBaselineAsync("sarah");

        revisions.Current = ResourceRevision.Create("126");
        await conflicts.EvaluateRemoteChangeAsync(ContentResource());
        Assert.Equal(ConflictState.RemoteChangeAvailable, (await conflicts.GetConflictStateAsync("sarah"))!.State);

        await editing.SetActivityAsync("sarah", ResourceActivity.UnsavedChanges);
        ConflictMutationResult recalc = await conflicts.RecalculateForSessionAsync("sarah");
        Assert.Equal(ConflictState.ConflictRisk, recalc.State!.State);
        Assert.True(recalc.State.HasUnsavedChanges);
    }

    [Fact]
    public async Task Self_Toast_Exclusion_Does_Not_Suppress_Cross_Tab_Conflict()
    {
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("tab-a", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("tab-b", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("tab-a", ContentClaim());
        await resources.SetSessionResourceAsync("tab-b", ContentClaim());
        await conflicts.CaptureBaselineAsync("tab-a");
        await conflicts.CaptureBaselineAsync("tab-b");
        await editing.SetActivityAsync("tab-b", ResourceActivity.UnsavedChanges);

        RecordingChangePublisher changePublisher = new();
        RecordingConflictPublisher conflictPublisher = new();
        ChangeNotificationService changes = new(
            store,
            changePublisher,
            new ChangeNotificationCoalescer(new Microsoft.AspNetCore.Http.HttpContextAccessor(), NullLogger<ChangeNotificationCoalescer>.Instance),
            conflicts,
            conflictPublisher,
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            NullLogger<ChangeNotificationService>.Instance,
            new ManualTimeProvider(Start));

        revisions.Current = ResourceRevision.Create("126");
        await changes.PublishAsync(
            ContentResource(),
            CollaborationChangeType.Saved,
            "About Us",
            CollaborationChangeActor.FromUser(new CollaborationUser("u-sarah", "Sarah")),
            revision: ResourceRevision.Create("126"));

        // Actor excluded from toast. Dirty Tab B keeps ConflictRisk; clean Tab A
        // accepts the own-write revision (no false "review latest" for solo/publish).
        Assert.Empty(changePublisher.Notifications);
        Assert.Contains(conflictPublisher.Changes, c => c.ConnectionId == "tab-b" && c.State.State == ConflictState.ConflictRisk);
        Assert.Contains(conflictPublisher.Changes, c => c.ConnectionId == "tab-a" && c.State.State == ConflictState.None);
        Assert.Equal("126", (await conflicts.GetConflictStateAsync("tab-a"))!.BaselineRevision);
        Assert.Equal("125", (await conflicts.GetConflictStateAsync("tab-b"))!.BaselineRevision);
    }

    [Fact]
    public async Task Solo_Dirty_Actor_Own_Publish_Accepts_Baseline_Without_Review_Prompt()
    {
        // Single-tab editors often still report UnsavedChanges when ContentPublished fires.
        // That must not surface ConflictRisk / "Review latest" for their own write.
        (PresenceService presence, ResourcePresenceService resources, EditingAwarenessService editing, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("solo", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("solo", ContentClaim());
        await conflicts.CaptureBaselineAsync("solo");
        await editing.SetActivityAsync("solo", ResourceActivity.UnsavedChanges);

        RecordingChangePublisher changePublisher = new();
        RecordingConflictPublisher conflictPublisher = new();
        ChangeNotificationService changes = new(
            store,
            changePublisher,
            new ChangeNotificationCoalescer(new Microsoft.AspNetCore.Http.HttpContextAccessor(), NullLogger<ChangeNotificationCoalescer>.Instance),
            conflicts,
            conflictPublisher,
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            NullLogger<ChangeNotificationService>.Instance,
            new ManualTimeProvider(Start));

        revisions.Current = ResourceRevision.Create("126");
        await changes.PublishAsync(
            ContentResource(),
            CollaborationChangeType.Published,
            "About Us",
            CollaborationChangeActor.FromUser(new CollaborationUser("u-sarah", "Sarah")),
            revision: ResourceRevision.Create("126"));

        Assert.Empty(changePublisher.Notifications);
        Assert.Contains(conflictPublisher.Changes, c => c.ConnectionId == "solo" && c.State.State == ConflictState.None);
        Assert.Equal("126", (await conflicts.GetConflictStateAsync("solo"))!.BaselineRevision);
        Assert.Equal(ConflictState.None, (await conflicts.GetConflictStateAsync("solo"))!.State);
    }

    [Fact]
    public async Task Own_Publish_Does_Not_Prompt_Clean_Actor_Tab_To_Review()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("solo", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("other", "u-ahmed", "Ahmed"));
        await resources.SetSessionResourceAsync("solo", ContentClaim());
        await resources.SetSessionResourceAsync("other", ContentClaim());
        await conflicts.CaptureBaselineAsync("solo");
        await conflicts.CaptureBaselineAsync("other");

        RecordingChangePublisher changePublisher = new();
        RecordingConflictPublisher conflictPublisher = new();
        ChangeNotificationService changes = new(
            store,
            changePublisher,
            new ChangeNotificationCoalescer(new Microsoft.AspNetCore.Http.HttpContextAccessor(), NullLogger<ChangeNotificationCoalescer>.Instance),
            conflicts,
            conflictPublisher,
            new Microsoft.AspNetCore.Http.HttpContextAccessor(),
            NullLogger<ChangeNotificationService>.Instance,
            new ManualTimeProvider(Start));

        revisions.Current = ResourceRevision.Create("126");
        await changes.PublishAsync(
            ContentResource(),
            CollaborationChangeType.Published,
            "About Us",
            CollaborationChangeActor.FromUser(new CollaborationUser("u-sarah", "Sarah")),
            revision: ResourceRevision.Create("126"));

        Assert.Equal(["other"], changePublisher.LastConnectionIds);
        Assert.Contains(conflictPublisher.Changes, c => c.ConnectionId == "solo" && c.State.State == ConflictState.None);
        Assert.Contains(conflictPublisher.Changes, c => c.ConnectionId == "other" && c.State.State == ConflictState.RemoteChangeAvailable);
        Assert.Equal(ConflictState.None, (await conflicts.GetConflictStateAsync("solo"))!.State);
        Assert.Equal(ConflictState.RemoteChangeAvailable, (await conflicts.GetConflictStateAsync("other"))!.State);
    }

    [Fact]
    public async Task Navigation_And_Clear_Remove_Conflict_State()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, InMemoryPresenceStore store) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await conflicts.CaptureBaselineAsync("sarah");
        revisions.Current = ResourceRevision.Create("126");
        await conflicts.EvaluateRemoteChangeAsync(ContentResource());

        await conflicts.ClearSessionConflictAsync("sarah");
        PresenceSession cleared = (await store.FindByConnectionIdAsync("sarah"))!;
        Assert.Null(cleared.BaselineRevision);
        Assert.Equal(ConflictState.None, cleared.ConflictState);
        Assert.False(cleared.ConflictDetectionAvailable);

        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await conflicts.CaptureBaselineAsync("sarah");
        PresenceSession session = (await store.FindByConnectionIdAsync("sarah"))!;
        session.SetCurrentResource(null);
        Assert.Null(session.BaselineRevision);
        Assert.Equal(ConflictState.None, session.ConflictState);
    }

    [Fact]
    public async Task Duplicate_Remote_Evaluation_Does_Not_Spam_When_State_Unchanged()
    {
        (PresenceService presence, ResourcePresenceService resources, _, ConflictDetectionService conflicts, MutableRevisionResolver revisions, _) =
            CreateSut();
        revisions.Current = ResourceRevision.Create("125");
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await conflicts.CaptureBaselineAsync("sarah");
        revisions.Current = ResourceRevision.Create("126");

        IReadOnlyList<SessionConflictChange> first = await conflicts.EvaluateRemoteChangeAsync(ContentResource());
        IReadOnlyList<SessionConflictChange> second = await conflicts.EvaluateRemoteChangeAsync(ContentResource());
        Assert.Single(first);
        Assert.Empty(second);
    }

    private sealed class RecordingChangePublisher : IChangeNotificationPublisher
    {
        public List<CollaborationChangeNotification> Notifications { get; } = new();

        public IReadOnlyList<string> LastConnectionIds { get; private set; } = Array.Empty<string>();

        public Task PublishToConnectionsAsync(
            IReadOnlyList<string> connectionIds,
            CollaborationChangeNotification notification,
            CancellationToken cancellationToken = default)
        {
            LastConnectionIds = connectionIds.ToArray();
            Notifications.Add(notification);
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingConflictPublisher : IConflictChangePublisher
    {
        public List<SessionConflictChange> Changes { get; } = new();

        public Task PublishToConnectionAsync(
            string connectionId,
            SessionConflictState state,
            CancellationToken cancellationToken = default)
        {
            Changes.Add(new SessionConflictChange(connectionId, state));
            return Task.CompletedTask;
        }

        public Task PublishChangesAsync(
            IReadOnlyList<SessionConflictChange> changes,
            CancellationToken cancellationToken = default)
        {
            Changes.AddRange(changes);
            return Task.CompletedTask;
        }
    }
}
