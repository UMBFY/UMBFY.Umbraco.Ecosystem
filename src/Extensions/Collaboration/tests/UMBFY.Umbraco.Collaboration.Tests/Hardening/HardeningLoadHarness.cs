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
using UMBFY.Umbraco.Collaboration.Services;

namespace UMBFY.Umbraco.Collaboration.Tests.Hardening;

/// <summary>
/// Small reusable COL-12 load harness (no new test framework).
/// Parameters: Users, SessionsPerUser, NodeCount, ReconnectCycles, EventCount.
/// </summary>
public sealed class HardeningLoadHarness
{
    public HardeningLoadParams Params { get; }

    public ManualTimeProvider Time { get; }

    public PresenceOptions PresenceOptions { get; }

    public InMemoryPresenceStore Store { get; }

    public PresenceService Presence { get; }

    public ResourcePresenceService Resources { get; }

    public EditingAwarenessService Editing { get; }

    public ConflictDetectionService Conflicts { get; }

    public ChangeNotificationService Changes { get; }

    public RecordingChangePublisher ChangePublisher { get; }

    public HardeningLoadHarness(HardeningLoadParams? parameters = null)
    {
        Params = parameters ?? HardeningLoadParams.CiFast;
        PresenceOptions = new PresenceOptions
        {
            HeartbeatInterval = TimeSpan.FromSeconds(1),
            AwayAfter = TimeSpan.FromSeconds(30),
            SessionExpiresAfter = TimeSpan.FromSeconds(60),
            CleanupInterval = TimeSpan.FromSeconds(5),
        };
        Time = new ManualTimeProvider(DateTimeOffset.Parse("2026-08-27T00:00:00Z"));
        Store = new InMemoryPresenceStore();
        CollaborationResourceResolver resolver = new();
        Presence = new PresenceService(Store, Options.Create(PresenceOptions), Time);
        Resources = new ResourcePresenceService(Store, resolver, Time);
        Editing = new EditingAwarenessService(Store, resolver, Time);
        Conflicts = new ConflictDetectionService(
            Store,
            new FixedRevisionResolver("1"),
            NullLogger<ConflictDetectionService>.Instance,
            Time);
        ChangePublisher = new RecordingChangePublisher();
        ChangeNotificationCoalescer coalescer = new(
            new HttpContextAccessor(),
            NullLogger<ChangeNotificationCoalescer>.Instance);
        Changes = new ChangeNotificationService(
            Store,
            ChangePublisher,
            coalescer,
            Conflicts,
            new NoopConflictPublisher(),
            new HttpContextAccessor(),
            NullLogger<ChangeNotificationService>.Instance,
            Time);
    }

    public string ConnId(int userIndex, int sessionIndex) =>
        $"u{userIndex}-s{sessionIndex}";

    public string UserKey(int userIndex) =>
        $"user-{userIndex:D4}";

    public async Task RegisterAllAsync()
    {
        List<Task> tasks = new(Params.Users * Params.SessionsPerUser);
        for (int u = 0; u < Params.Users; u++)
        {
            for (int s = 0; s < Params.SessionsPerUser; s++)
            {
                int user = u;
                int session = s;
                tasks.Add(Presence.RegisterSessionAsync(
                    new CollaborationConnectionContext(ConnId(user, session), UserKey(user), $"User {user}")));
            }
        }

        await Task.WhenAll(tasks);
    }

    public async Task HeartbeatAllAsync(bool isActive = true)
    {
        List<Task> tasks = new(Params.Users * Params.SessionsPerUser);
        for (int u = 0; u < Params.Users; u++)
        {
            for (int s = 0; s < Params.SessionsPerUser; s++)
            {
                tasks.Add(Presence.HeartbeatAsync(ConnId(u, s), isActive));
            }
        }

        await Task.WhenAll(tasks);
    }

    public async Task DisconnectAllAsync()
    {
        List<Task> tasks = new(Params.Users * Params.SessionsPerUser);
        for (int u = 0; u < Params.Users; u++)
        {
            for (int s = 0; s < Params.SessionsPerUser; s++)
            {
                tasks.Add(Presence.DisconnectSessionAsync(ConnId(u, s)));
            }
        }

        await Task.WhenAll(tasks);
    }

    public async Task EnterResourceAsync(int userIndex, int sessionIndex, Guid contentId)
    {
        string connectionId = ConnId(userIndex, sessionIndex);
        await Resources.SetSessionResourceAsync(
            connectionId,
            new ResourcePresenceClaim
            {
                ResourceType = "content",
                ResourceId = contentId.ToString("D"),
            });
    }

    public async Task SetActivityAsync(int userIndex, int sessionIndex, ResourceActivity activity)
    {
        await Editing.SetActivityAsync(ConnId(userIndex, sessionIndex), activity);
    }

    public async Task RunReconnectCyclesAsync(int? cycles = null)
    {
        int count = cycles ?? Params.ReconnectCycles;
        for (int i = 0; i < count; i++)
        {
            await DisconnectAllAsync();
            await RegisterAllAsync();
            await HeartbeatAllAsync();
        }
    }

    public async Task PublishBurstAsync(Guid contentId, int? eventCount = null)
    {
        int count = eventCount ?? Params.EventCount;
        CollaborationResource resource = new(CollaborationResourceType.Content, contentId.ToString("D"));
        CollaborationChangeActor actor = CollaborationChangeActor.FromUser(
            new CollaborationUser("actor-system", "Actor"));

        for (int i = 0; i < count; i++)
        {
            await Changes.PublishAsync(
                resource,
                i % 3 == 0 ? CollaborationChangeType.Published : CollaborationChangeType.Saved,
                $"Doc {contentId:N}",
                actor,
                revision: ResourceRevision.Create((i + 2).ToString()));
        }
    }

    public sealed class RecordingChangePublisher : IChangeNotificationPublisher
    {
        public int PublishCount { get; private set; }

        public List<string> EventIds { get; } = new();

        public Task PublishToConnectionsAsync(
            IReadOnlyList<string> connectionIds,
            CollaborationChangeNotification notification,
            CancellationToken cancellationToken = default)
        {
            PublishCount++;
            EventIds.Add(notification.EventId);
            return Task.CompletedTask;
        }
    }

    private sealed class NoopConflictPublisher : IConflictChangePublisher
    {
        public Task PublishToConnectionAsync(
            string connectionId,
            SessionConflictState state,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task PublishChangesAsync(
            IReadOnlyList<SessionConflictChange> changes,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FixedRevisionResolver : ICollaborationResourceRevisionResolver
    {
        private readonly string _value;

        public FixedRevisionResolver(string value) => _value = value;

        public Task<ResourceRevision?> TryResolveAsync(
            CollaborationResource resource,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ResourceRevision?>(ResourceRevision.Create(_value));
    }
}

public sealed record HardeningLoadParams(
    int Users,
    int SessionsPerUser,
    int NodeCount,
    int ReconnectCycles,
    int EventCount)
{
    /// <summary>Deterministic CI-fast profile.</summary>
    public static HardeningLoadParams CiFast { get; } = new(
        Users: 25,
        SessionsPerUser: 2,
        NodeCount: 2,
        ReconnectCycles: 50,
        EventCount: 50);

    /// <summary>Optional extended soak (workflow_dispatch / env flag).</summary>
    public static HardeningLoadParams ExtendedSoak { get; } = new(
        Users: 100,
        SessionsPerUser: 3,
        NodeCount: 2,
        ReconnectCycles: 50,
        EventCount: 100);
}
