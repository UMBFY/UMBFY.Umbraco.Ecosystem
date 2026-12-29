using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Teamwork;
using Xunit;

namespace UMBFY.Umbraco.Collaboration.Tests;

public sealed class ActivityHistoryTests
{
    [Fact]
    public void History_is_opt_in_with_bounded_retention()
    {
        ActivityHistoryOptions defaults = new();
        Assert.False(defaults.Enabled);
        Assert.Equal(90, defaults.RetentionDays);
        Assert.True(defaults.IsValid);
        Assert.False(new ActivityHistoryOptions { RetentionDays = 0 }.IsValid);
        Assert.False(new ActivityHistoryOptions { RetentionDays = 3651 }.IsValid);
    }

    [Fact]
    public void Disabling_discards_the_entire_pending_queue_before_reenabling()
    {
        ActivityHistoryRecorder recorder = new(TimeProvider.System);
        DiscussionResource resource = new("content", Guid.NewGuid());
        Guid actor = Guid.NewGuid();
        recorder.Record(resource, actor, "saved");
        Assert.False(recorder.TryRead(out _));

        recorder.SetEnabled(true);
        for (int i = 0; i < 1024; i++)
            recorder.Record(resource, actor, "saved");

        recorder.SetEnabled(false);
        recorder.Record(resource, actor, "published");
        Assert.False(recorder.TryRead(out _));
        recorder.SetEnabled(true);
        recorder.Record(resource, actor, "unpublished");
        Assert.True(recorder.TryRead(out var row));
        Assert.Equal("unpublished", row!.EventType);
        Assert.Equal(actor, row.ActorKey);
        Assert.False(recorder.TryRead(out _));
    }

    [Theory]
    [InlineData("saved", true)]
    [InlineData("published", true)]
    [InlineData("unpublished", true)]
    [InlineData("discussion-created", true)]
    [InlineData("task-status-changed", true)]
    [InlineData("presence", false)]
    [InlineData("typing", false)]
    [InlineData("login", false)]
    public void Event_allowlist_only_contains_editorial_events(string eventType, bool allowed) =>
        Assert.Equal(allowed, ActivityHistoryRecorder.ValidEvent(eventType));
}
