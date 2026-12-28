using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Teamwork.Persistence;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

/// <summary>Best-effort editorial metadata only. No native write waits for the history database.</summary>
public sealed class ActivityHistoryRecorder(TimeProvider clock)
{
    private readonly Channel<ActivityHistoryRow> _queue = Channel.CreateBounded<ActivityHistoryRow>(
        new BoundedChannelOptions(1024) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
    private readonly object _gate = new();
    private bool _enabled;

    internal void SetEnabled(bool enabled)
    {
        // The worker owns queue reads. Synchronize the in-memory policy gate and producers so
        // a disabled interval cannot leave a backlog that gets written after re-enabling.
        lock (_gate)
        {
            _enabled = enabled;
            if (!enabled)
                while (_queue.Reader.TryRead(out _)) { }
        }
    }
    internal bool TryRead(out ActivityHistoryRow? row) => _queue.Reader.TryRead(out row);

    public static bool ValidEvent(string value) => value is "saved" or "published" or "unpublished" or
        "discussion-created" or "discussion-resolved" or "discussion-reopened" or
        "task-created" or "task-updated" or "task-status-changed";

    public void Record(DiscussionResource resource, Guid actor, string eventType, DiscussionThread? thread = null)
    {
        if (actor == Guid.Empty || !ValidEvent(eventType)) return;
        lock (_gate)
        {
            if (!_enabled) return;
            _queue.Writer.TryWrite(new ActivityHistoryRow
            {
                ResourceKey = resource.Key, ResourceType = resource.Kind, ActorKey = actor,
                EventType = eventType, CreatedUtc = clock.GetUtcNow().UtcDateTime,
                Culture = thread?.EffectiveCulture, ThreadKey = thread?.ThreadKey,
            });
        }
    }
}

public sealed class ActivityHistoryWorker(ActivityHistoryRecorder recorder, ActivityHistoryStore store,
    ActivityHistorySettings settings, IRuntimeState runtime, IOptionsMonitor<CollaborationOptions> collaboration,
    TimeProvider clock, ILogger<ActivityHistoryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateTime cleanup = DateTime.MinValue;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(2), clock, stoppingToken).ConfigureAwait(false);
                try
                {
                    if (runtime.Level != RuntimeLevel.Run) { recorder.SetEnabled(false); continue; }
                    ActivityHistoryOptions policy = settings.Get();
                    bool enabled = policy.Enabled && collaboration.CurrentValue.Enabled;
                    recorder.SetEnabled(enabled);
                    for (int i = 0; i < 100 && recorder.TryRead(out ActivityHistoryRow? row); i++)
                        if (enabled && row is not null) store.Append(row);
                    DateTime now = clock.GetUtcNow().UtcDateTime;
                    if (now >= cleanup)
                    {
                        store.DeleteExpired(now.AddDays(-policy.RetentionDays));
                        cleanup = now.AddMinutes(1);
                    }
                }
                catch (Exception ex)
                {
                    recorder.SetEnabled(false);
                    logger.LogWarning(ex, "Collaboration activity history unavailable; editorial operations are unaffected.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally { recorder.SetEnabled(false); }
    }
}
