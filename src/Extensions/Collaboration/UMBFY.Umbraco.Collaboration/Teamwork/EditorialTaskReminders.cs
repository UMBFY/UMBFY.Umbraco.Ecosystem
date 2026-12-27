using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Teamwork;

public static class EditorialTaskReminderRules
{
    public const string DueSoon = "task-due";
    public const string Overdue = "task-overdue";

    public static bool IsReminder(string eventType) => eventType is DueSoon or Overdue;

    public static DateOnly Today(TimeProvider clock, TimeZoneInfo timeZone) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(clock.GetUtcNow(), timeZone).DateTime);

    public static string? DueEvent(DiscussionThread thread, DateOnly today, int leadDays)
    {
        if (!TryGetDeadline(thread, out _, out DateOnly date)) return null;
        int days = date.DayNumber - today.DayNumber;
        return days < 0 ? Overdue : days <= leadDays ? DueSoon : null;
    }

    // The same key is used for the notification and event. It is stable across retries, nodes,
    // reads/dismissals and unrelated edits, but changes for a different assignee, date or stage.
    public static Guid? EventKey(DiscussionThread thread, Guid recipient, string eventType)
    {
        if (!IsReminder(eventType) || !TryGetDeadline(thread, out Guid assignee, out DateOnly date) ||
            recipient != assignee) return null;
        string identity = $"umbfy:collaboration:task-reminder:v1:{thread.ThreadKey:D}:{assignee:D}:" +
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ":" + eventType;
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(identity)).AsSpan(0, 16));
    }

    private static bool TryGetDeadline(DiscussionThread thread, out Guid assignee, out DateOnly date)
    {
        assignee = Guid.Empty;
        date = default;
        if (thread.Deleted || thread.Resolved || EditorialTaskRules.For(thread) is not { } task ||
            task.AssigneeKey == Guid.Empty || task.State is not ("open" or "in-progress" or "awaiting-review") ||
            !DateOnly.TryParseExact(task.DueDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return false;
        assignee = task.AssigneeKey;
        return true;
    }
}

public interface IEditorialTaskReminderStore
{
    IReadOnlyList<DiscussionCatalogCandidate> ListDueTasks(DateOnly through, Guid? after, int take);
    bool HasEmitted(Guid recipient, Guid eventKey);
    bool TryEmit(DiscussionCatalogCandidate candidate, Guid recipient, string eventType, Guid eventKey);
}

/// <summary>One bounded page per pass; the caller resumes the scan across passes.</summary>
public sealed class EditorialTaskReminderProcessor(IEditorialTaskReminderStore store,
    IDiscussionResourceAccess access, IDiscussionPropertyAccess properties, IDiscussionInboxInvalidation invalidation)
{
    public const int BatchSize = 100;

    public async Task<Guid?> ProcessPageAsync(DateOnly today, int leadDays, Guid? after, CancellationToken cancellationToken)
    {
        DateOnly through = today.AddDays(Math.Min(leadDays, DateOnly.MaxValue.DayNumber - today.DayNumber));
        IReadOnlyList<DiscussionCatalogCandidate> rows = store.ListDueTasks(through, after, BatchSize);
        HashSet<Guid> recipients = [];
        foreach (DiscussionCatalogCandidate row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (EditorialTaskRules.For(row.Thread) is not { } task ||
                EditorialTaskReminderRules.DueEvent(row.Thread, today, leadDays) is not string eventType ||
                EditorialTaskReminderRules.EventKey(row.Thread, task.AssigneeKey, eventType) is not Guid eventKey ||
                store.HasEmitted(task.AssigneeKey, eventKey))
                continue;

            // Authorization uses today's user/resource/culture permissions, never a historical assignment.
            if (!await access.CanAccessAsync(task.AssigneeKey, row.Resource, cancellationToken).ConfigureAwait(false) ||
                !await PropertyDiscussionProjection.CanReadAsync(properties, task.AssigneeKey, row.Resource, row.Thread, cancellationToken).ConfigureAwait(false))
                continue;
            cancellationToken.ThrowIfCancellationRequested();
            if (store.TryEmit(row, task.AssigneeKey, eventType, eventKey))
                recipients.Add(task.AssigneeKey);
        }

        if (recipients.Count > 0)
            await invalidation.NotifyAsync(recipients).ConfigureAwait(false);
        return rows.Count == BatchSize ? rows[^1].Thread.ThreadKey : null;
    }
}

public sealed class EditorialTaskReminderHostedService(EditorialTaskReminderProcessor processor,
    IRuntimeState runtime, IOptionsMonitor<CollaborationOptions> collaboration,
    IOptionsMonitor<EditorialTaskReminderOptions> options, TimeProvider clock,
    ILogger<EditorialTaskReminderHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        Guid? after = null;
        bool warned = false;
        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                int delaySeconds = 60;
                try
                {
                    EditorialTaskReminderOptions current = options.CurrentValue;
                    delaySeconds = Math.Clamp(current.IntervalSeconds, 5, 3600);
                    bool enabled = collaboration.CurrentValue.Enabled && current.Enabled && runtime.Level == RuntimeLevel.Run;
                    if (!enabled)
                    {
                        after = null;
                    }
                    else if (!current.TryGetTimeZone(out TimeZoneInfo? zone) || zone is null)
                    {
                        if (!warned) logger.LogWarning("Collaboration task reminder options are invalid; reminders are paused.");
                        warned = true;
                        after = null;
                    }
                    else
                    {
                        warned = false;
                        DateOnly today = EditorialTaskReminderRules.Today(clock, zone);
                        // Cap the work per tick. Large sites resume from the last key, without starving later pages.
                        for (int page = 0; page < 5; page++)
                        {
                            after = await processor.ProcessPageAsync(today, current.LeadDays, after, stoppingToken).ConfigureAwait(false);
                            if (after is null) break;
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    // Invalid config, database startup, outages and transient races cannot stop the CMS or the next sweep.
                    logger.LogWarning(ex, "Collaboration task reminder sweep failed; it will retry.");
                }

                await Task.Delay(TimeSpan.FromSeconds(delaySeconds), clock, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }
}
