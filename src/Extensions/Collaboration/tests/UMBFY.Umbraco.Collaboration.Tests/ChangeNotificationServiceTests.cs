using Microsoft.AspNetCore.Http;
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

public sealed class ChangeNotificationServiceTests
{
    private static readonly Guid ContentId = Guid.Parse("15f00000-0000-0000-0000-000000000001");
    private static readonly Guid OtherId = Guid.Parse("15f00000-0000-0000-0000-000000000099");
    private static readonly Guid MediaId = Guid.Parse("a1900000-0000-0000-0000-000000000002");
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-08-26T16:00:00Z");

    private static (
        PresenceService Presence,
        ResourcePresenceService Resources,
        ChangeNotificationService Changes,
        RecordingPublisher Publisher,
        ChangeNotificationCoalescer Coalescer,
        HttpContextAccessor Http,
        DefaultHttpContext HttpContext,
        ConflictDetectionService Conflicts,
        MutableRevisionResolver Revisions) CreateSut(bool withHttpContext)
    {
        PresenceOptions options = new();
        ManualTimeProvider time = new(Start);
        InMemoryPresenceStore store = new();
        Services.CollaborationResourceResolver resolver = new();
        PresenceService presence = new(store, Options.Create(options), time);
        ResourcePresenceService resources = new(store, resolver, time);
        RecordingPublisher publisher = new();
        HttpContextAccessor http = new();
        DefaultHttpContext httpContext = new();
        if (withHttpContext)
        {
            http.HttpContext = httpContext;
        }

        MutableRevisionResolver revisions = new("125");
        ConflictDetectionService conflicts = new(
            store,
            revisions,
            NullLogger<ConflictDetectionService>.Instance,
            time);
        RecordingConflictPublisher conflictPublisher = new();
        ChangeNotificationCoalescer coalescer = new(http, NullLogger<ChangeNotificationCoalescer>.Instance);
        ChangeNotificationService changes = new(
            store,
            publisher,
            coalescer,
            conflicts,
            conflictPublisher,
            http,
            NullLogger<ChangeNotificationService>.Instance,
            time);
        return (presence, resources, changes, publisher, coalescer, http, httpContext, conflicts, revisions);
    }

    private static CollaborationConnectionContext Conn(string connectionId, string userKey, string name) =>
        new(connectionId, userKey, name);

    private static ResourcePresenceClaim ContentClaim(Guid? id = null) =>
        new() { ResourceType = "content", ResourceId = (id ?? ContentId).ToString("D") };

    private static ResourcePresenceClaim MediaClaim() =>
        new() { ResourceType = "media", ResourceId = MediaId.ToString("D") };

    private static CollaborationChangeActor UserActor(string key, string name) =>
        CollaborationChangeActor.FromUser(new CollaborationUser(key, name));

    private static CollaborationResource ContentResource(Guid? id = null) =>
        new(CollaborationResourceType.Content, (id ?? ContentId).ToString("D"));

    private static async Task CompleteHttpAsync(DefaultHttpContext httpContext)
    {
        await httpContext.Response.CompleteAsync();
    }

    [Fact]
    public async Task Content_Saved_Notifies_Relevant_Collaborators_Only_And_Excludes_Actor()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) = CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("ahmed", "u-ahmed", "Ahmed"));
        await presence.RegisterSessionAsync(Conn("john", "u-john", "John"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        await resources.SetSessionResourceAsync("ahmed", ContentClaim(OtherId));
        await resources.SetSessionResourceAsync("john", ContentClaim());

        await changes.PublishAsync(
            ContentResource(),
            CollaborationChangeType.Saved,
            "About Us",
            UserActor("u-john", "John"));

        CollaborationChangeNotification notification = Assert.Single(publisher.Notifications);
        Assert.Equal(CollaborationChangeType.Saved, notification.ChangeType);
        Assert.Equal($"content:{ContentId:D}", notification.Resource.ResourceKey);
        Assert.Equal("About Us", notification.Resource.DisplayName);
        Assert.Equal("u-john", notification.Actor.ActorKey);
        Assert.Equal(["sarah"], publisher.LastConnectionIds);
    }

    [Fact]
    public async Task Content_Published_Suppresses_Paired_Saved_On_Http_Request()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, DefaultHttpContext httpContext, _, _) =
            CreateSut(withHttpContext: true);
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Saved, "About Us", UserActor("u-john", "John"));
        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Published, "About Us", UserActor("u-john", "John"));
        await CompleteHttpAsync(httpContext);

        CollaborationChangeNotification notification = Assert.Single(publisher.Notifications);
        Assert.Equal(CollaborationChangeType.Published, notification.ChangeType);
    }

    [Fact]
    public async Task Explicit_Save_Emits_Saved_Once()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) =
            CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Saved, "About Us", UserActor("u-john", "John"));
        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Saved, "About Us", UserActor("u-john", "John"));

        Assert.Equal(2, publisher.Notifications.Count);
        Assert.All(publisher.Notifications, n => Assert.Equal(CollaborationChangeType.Saved, n.ChangeType));
    }

    [Fact]
    public async Task Media_Saved_Uses_Media_Resource_Key()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) =
            CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", MediaClaim());

        await changes.PublishAsync(
            new CollaborationResource(CollaborationResourceType.Media, MediaId.ToString("D")),
            CollaborationChangeType.Saved,
            "Hero.png",
            UserActor("u-john", "John"));

        CollaborationChangeNotification notification = Assert.Single(publisher.Notifications);
        Assert.Equal($"media:{MediaId:D}", notification.Resource.ResourceKey);
        Assert.Equal("Hero.png", notification.Resource.DisplayName);
    }

    [Fact]
    public async Task System_Actor_Does_Not_Throw_And_Is_Not_Fabricated_As_User()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) =
            CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        await changes.PublishAsync(
            ContentResource(),
            CollaborationChangeType.Saved,
            "About Us",
            CollaborationChangeActor.System);

        CollaborationChangeNotification notification = Assert.Single(publisher.Notifications);
        Assert.Equal(CollaborationActorKind.System, notification.Actor.Kind);
        Assert.Null(notification.Actor.ActorKey);
        Assert.Equal("System", notification.Actor.DisplayName);
        Assert.Equal(["sarah"], publisher.LastConnectionIds);
    }

    [Fact]
    public async Task Actor_Other_Tabs_Are_Excluded_From_Self_Notification()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) =
            CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("john-a", "u-john", "John"));
        await presence.RegisterSessionAsync(Conn("john-b", "u-john", "John"));
        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("john-a", ContentClaim());
        await resources.SetSessionResourceAsync("john-b", ContentClaim());
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Published, "About Us", UserActor("u-john", "John"));

        Assert.Equal(["sarah"], publisher.LastConnectionIds);
    }

    [Fact]
    public async Task Recipient_With_Two_Tabs_Receives_Same_Event_On_Both_Connections()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, _, _, _, _) =
            CreateSut(withHttpContext: false);
        await presence.RegisterSessionAsync(Conn("sarah-a", "u-sarah", "Sarah"));
        await presence.RegisterSessionAsync(Conn("sarah-b", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah-a", ContentClaim());
        await resources.SetSessionResourceAsync("sarah-b", ContentClaim());

        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Saved, "About Us", UserActor("u-john", "John"));

        Assert.Single(publisher.Notifications);
        Assert.Equal(2, publisher.LastConnectionIds.Count);
        Assert.Contains("sarah-a", publisher.LastConnectionIds);
        Assert.Contains("sarah-b", publisher.LastConnectionIds);
        Assert.False(string.IsNullOrWhiteSpace(publisher.Notifications[0].EventId));
    }

    [Fact]
    public async Task Collaborator_With_UnsavedChanges_Still_Receives_Remote_Change()
    {
        (PresenceService presence, ResourcePresenceService resources, ChangeNotificationService changes, RecordingPublisher publisher, _, HttpContextAccessor _, DefaultHttpContext _, _, _) =
            CreateSut(withHttpContext: false);
        InMemoryPresenceStore store = new();
        // Re-create with access to store for activity assertion
        PresenceOptions options = new();
        ManualTimeProvider time = new(Start);
        store = new();
        Services.CollaborationResourceResolver resolver = new();
        presence = new(store, Options.Create(options), time);
        resources = new(store, resolver, time);
        publisher = new();
        HttpContextAccessor http = new();
        ChangeNotificationCoalescer coalescer = new(http, NullLogger<ChangeNotificationCoalescer>.Instance);
        MutableRevisionResolver revisions = new("125");
        ConflictDetectionService conflicts = new(store, revisions, NullLogger<ConflictDetectionService>.Instance, time);
        changes = new(store, publisher, coalescer, conflicts, new RecordingConflictPublisher(), http, NullLogger<ChangeNotificationService>.Instance, time);

        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());
        PresenceSession session = (await store.FindByConnectionIdAsync("sarah"))!;
        session.SetResourceActivity(ResourceActivity.UnsavedChanges);
        await store.UpsertSessionAsync(session);

        await changes.PublishAsync(ContentResource(), CollaborationChangeType.Published, "About Us", UserActor("u-john", "John"));

        Assert.Single(publisher.Notifications);
        PresenceSession after = (await store.FindByConnectionIdAsync("sarah"))!;
        Assert.Equal(ResourceActivity.UnsavedChanges, after.ResourceActivity);
    }

    [Fact]
    public async Task Publisher_Failure_Is_Isolated()
    {
        PresenceOptions options = new();
        ManualTimeProvider time = new(Start);
        InMemoryPresenceStore store = new();
        Services.CollaborationResourceResolver resolver = new();
        PresenceService presence = new(store, Options.Create(options), time);
        ResourcePresenceService resources = new(store, resolver, time);
        HttpContextAccessor http = new();
        ChangeNotificationCoalescer coalescer = new(http, NullLogger<ChangeNotificationCoalescer>.Instance);
        MutableRevisionResolver revisions = new("125");
        ConflictDetectionService conflicts = new(
            store,
            revisions,
            NullLogger<ConflictDetectionService>.Instance,
            time);
        ChangeNotificationService changes = new(
            store,
            new ThrowingPublisher(),
            coalescer,
            conflicts,
            new RecordingConflictPublisher(),
            http,
            NullLogger<ChangeNotificationService>.Instance,
            time);

        await presence.RegisterSessionAsync(Conn("sarah", "u-sarah", "Sarah"));
        await resources.SetSessionResourceAsync("sarah", ContentClaim());

        Exception? ex = await Record.ExceptionAsync(() =>
            changes.PublishAsync(ContentResource(), CollaborationChangeType.Saved, "About Us", UserActor("u-john", "John")));

        Assert.Null(ex);
    }

    [Fact]
    public void ChangeNotificationDto_Omits_Secrets_And_Content_Values()
    {
        CollaborationChangeNotification notification = new(
            EventId: Guid.NewGuid().ToString("D"),
            Resource: new ResolvedResourcePresence(ContentResource(), "About Us"),
            ChangeType: CollaborationChangeType.Saved,
            Actor: UserActor("u-john", "John"),
            OccurredAt: Start);

        Realtime.ChangeNotificationDto dto = Realtime.ChangeNotificationDto.From(notification);
        string json = System.Text.Json.JsonSerializer.Serialize(dto);
        Assert.DoesNotContain("ConnectionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("email", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("body", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Saved", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Hub_Does_Not_Expose_Client_Callable_Change_Publish()
    {
        string[] publicMethods = typeof(Realtime.CollaborationHub)
            .GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly)
            .Select(m => m.Name)
            .ToArray();

        Assert.DoesNotContain("PublishChange", publicMethods);
        Assert.DoesNotContain("NotifySaved", publicMethods);
        Assert.DoesNotContain("NotifyPublished", publicMethods);
    }

    private sealed class RecordingPublisher : IChangeNotificationPublisher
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

    private sealed class ThrowingPublisher : IChangeNotificationPublisher
    {
        public Task PublishToConnectionsAsync(
            IReadOnlyList<string> connectionIds,
            CollaborationChangeNotification notification,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");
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

    private sealed class MutableRevisionResolver : ICollaborationResourceRevisionResolver
    {
        public MutableRevisionResolver(string initial) => Current = ResourceRevision.Create(initial);

        public ResourceRevision? Current { get; set; }

        public Task<ResourceRevision?> TryResolveAsync(
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);
    }
}
