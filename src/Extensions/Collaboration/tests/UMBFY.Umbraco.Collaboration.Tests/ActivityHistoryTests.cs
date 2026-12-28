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
