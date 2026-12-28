using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class EditorialTaskReminderTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private readonly Guid _assignee = Guid.NewGuid();

    [Theory]
    [InlineData("2026-12-26", "task-overdue")]
    [InlineData("2026-12-27", "task-due")]
    [InlineData("2026-12-28", "task-due")]
    [InlineData("2026-12-29", null)]
    [InlineData(null, null)]
    [InlineData("not a date", null)]
    public void Due_event_uses_local_calendar_date_and_lead_days(string? due, string? expected) =>
        Assert.Equal(expected, EditorialTaskReminderRules.DueEvent(Candidate(due).Thread, Today, 1));

    [Theory]
    [InlineData("resolved", true, false)]
    [InlineData("cancelled", true, false)]
    [InlineData("open", false, true)]
    public void Terminal_or_deleted_tasks_are_not_reminded(string state, bool resolved, bool deleted)
    {
        var thread = Candidate("2026-12-26").Thread;
        thread = thread with { Task = thread.Task! with { State = state }, Resolved = resolved, Deleted = deleted };
        Assert.Null(EditorialTaskReminderRules.DueEvent(thread, Today, 1));
        Assert.Null(EditorialTaskReminderRules.EventKey(thread, _assignee, EditorialTaskReminderRules.Overdue));
    }

    [Fact]
    public void Schedule_is_configurable_with_safe_invalid_options()
    {
        EditorialTaskReminderOptions options = new();
        Assert.True(options.TryGetTimeZone(out var zone));
        Assert.Equal(TimeZoneInfo.Utc, zone);
        options.TimeZoneId = "Unknown/Zone";
        Assert.False(options.TryGetTimeZone(out _));
        options.TimeZoneId = "UTC";
        options.LeadDays = 31;
        Assert.False(options.TryGetTimeZone(out _));
        options.LeadDays = 2;
        options.IntervalSeconds = 0;
        Assert.False(options.TryGetTimeZone(out _));
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 27, 20, 0, 0, TimeSpan.Zero));
        var india = TimeZoneInfo.CreateCustomTimeZone("Test UTC+05:30", TimeSpan.FromHours(5.5), "Test", "Test");
        Assert.Equal(new DateOnly(2026, 12, 28), EditorialTaskReminderRules.Today(clock, india));
    }

    [Fact]
    public void Event_identity_survives_replies_and_edits_but_not_due_date_stage_or_recipient_changes()
    {
        var thread = Candidate("2026-12-28").Thread;
        Guid? Key(DiscussionThread t, string type = EditorialTaskReminderRules.DueSoon, Guid? recipient = null) =>
            EditorialTaskReminderRules.EventKey(t, recipient ?? _assignee, type);

        Guid? key = Key(thread);
        Assert.NotNull(key);
        Assert.Equal(key, Key(thread with { Version = 100, Body = "Edited" }));
        Assert.NotEqual(key, Key(thread, EditorialTaskReminderRules.Overdue));
        Assert.NotEqual(key, Key(thread with { Task = thread.Task! with { DueDate = "2026-12-27" } }));
        Guid other = Guid.NewGuid();
        var reassigned = thread with { Task = thread.Task! with { AssigneeKey = other } };
        Assert.Null(Key(reassigned));
        Assert.NotEqual(key, Key(reassigned, recipient: other));
    }

    [Fact]
    public async Task Processor_rechecks_permissions_skips_duplicates_and_invalidates_committed_recipients_only()
    {
        var due = Candidate("2026-12-28");
        var overdue = Candidate("2026-12-26");
        var denied = Candidate("2026-12-26");
        var cultureDenied = Candidate("2026-12-26");
        var stale = Candidate("2026-12-26");
        cultureDenied = cultureDenied with { Thread = cultureDenied.Thread with
        {
            Property = new(Guid.NewGuid(), "Title", "en-GB", "change-request", _assignee, "Editor", "open"),
        }};
        List<DiscussionCatalogCandidate> rows = [due, overdue, denied, cultureDenied, stale, Candidate("2026-12-30")];
        Store store = new(rows) { Stale = stale.Thread.ThreadKey };
        Access access = new(denied.Resource);
        Invalidation invalidation = new();
        TestPropertyAccess properties = new();
        properties.Denied.Add(_assignee);
        EditorialTaskReminderProcessor processor = new(store, access, properties, invalidation);
        Assert.Null(await processor.ProcessPageAsync(Today, 1, null, default));
        Assert.Equal(2, store.Emitted.Count);
        Assert.Equal(new[] { _assignee }, Assert.Single(invalidation.Calls));
        Assert.DoesNotContain(store.Emitted, e => e.Thread == denied.Thread.ThreadKey || e.Thread == cultureDenied.Thread.ThreadKey);
        Assert.Null(await processor.ProcessPageAsync(Today, 1, null, default));
        Assert.Equal(2, store.Emitted.Count);
        Assert.Single(invalidation.Calls);
        // The overdue stage of a previously reminded task is a distinct event.
        await processor.ProcessPageAsync(Today.AddDays(2), 1, null, default);
        Assert.Contains(store.Emitted, e => e.Thread == due.Thread.ThreadKey && e.Type == "task-overdue");
    }

    [Fact]
    public async Task Whole_page_variant_reminders_require_current_saved_language_access()
    {
        var english = Candidate("2026-12-28");
        var arabic = Candidate("2026-12-28");
        english = english with { Thread = english.Thread with { ResourceCulture = "en-GB" } };
        arabic = arabic with { Thread = arabic.Thread with { ResourceCulture = "ar-SA" } };
        Store store = new([english, arabic]);
        TestPropertyAccess properties = new() { VariantCultures = ["en-GB", "ar-SA"] };
        properties.DeniedCultures.Add((_assignee, "ar-SA"));
        var processor = new EditorialTaskReminderProcessor(store, new Access(null), properties, new Invalidation());
        await processor.ProcessPageAsync(Today, 1, null, default);
        Assert.Equal(english.Thread.ThreadKey, Assert.Single(store.Emitted).Thread);
        // Removing the saved variant is not permission to retarget to another culture.
        properties.DeniedCultures.Clear();
        properties.VariantCultures = ["en-GB"];
        await processor.ProcessPageAsync(Today, 1, null, default);
        Assert.Single(store.Emitted);
    }

    [Fact]
    public async Task Full_page_returns_cursor_so_later_tasks_are_not_starved()
    {
        var rows = Enumerable.Range(0, EditorialTaskReminderProcessor.BatchSize + 1)
            .Select(_ => Candidate("2026-12-26")).ToArray();
        Store store = new(rows);
        EditorialTaskReminderProcessor processor = new(store, new Access(null), new TestPropertyAccess(), new Invalidation());
        Guid? after = await processor.ProcessPageAsync(Today, 1, null, default);
        Assert.Equal(rows[EditorialTaskReminderProcessor.BatchSize - 1].Thread.ThreadKey, after);
        Assert.Null(await processor.ProcessPageAsync(Today, 1, after, default));
        Assert.Equal(rows.Length, store.Emitted.Count);
    }

    private DiscussionCatalogCandidate Candidate(string? due) => new(new("content", Guid.NewGuid()),
        new(Guid.NewGuid(), Guid.NewGuid(), "Creator", "Task", false, false, 1, DateTime.UtcNow, DateTime.UtcNow,
            Task: new(_assignee, "Editor", "open", "Task", "normal", due)));

    private sealed class FixedClock(DateTimeOffset utc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utc;
    }

    private sealed class Access(DiscussionResource? denied) : IDiscussionResourceAccess
    {
        public Task<bool> CanAccessAsync(Guid actorKey, DiscussionResource resource, CancellationToken cancellationToken) =>
            Task.FromResult(resource != denied);
    }

    private sealed class Invalidation : IDiscussionInboxInvalidation
    {
        public List<Guid[]> Calls { get; } = [];
        public Task NotifyAsync(IEnumerable<Guid> recipients)
        {
            Calls.Add(recipients.ToArray());
            return Task.CompletedTask;
        }
    }

    private sealed class Store(IReadOnlyList<DiscussionCatalogCandidate> rows) : IEditorialTaskReminderStore
    {
        public List<(Guid Recipient, Guid Key, Guid Thread, string Type)> Emitted { get; } = [];
        public Guid? Stale { get; init; }
        public IReadOnlyList<DiscussionCatalogCandidate> ListDueTasks(DateOnly through, Guid? after, int take) =>
            rows.Skip(after.HasValue ? rows.ToList().FindIndex(r => r.Thread.ThreadKey == after.Value) + 1 : 0).Take(take).ToArray();
        public bool HasEmitted(Guid recipient, Guid eventKey) => Emitted.Any(e => e.Recipient == recipient && e.Key == eventKey);
        public bool TryEmit(DiscussionCatalogCandidate candidate, Guid recipient, string eventType, Guid eventKey)
        {
            if (candidate.Thread.ThreadKey == Stale || HasEmitted(recipient, eventKey)) return false;
            Emitted.Add((recipient, eventKey, candidate.Thread.ThreadKey, eventType));
            return true;
        }
    }
}
