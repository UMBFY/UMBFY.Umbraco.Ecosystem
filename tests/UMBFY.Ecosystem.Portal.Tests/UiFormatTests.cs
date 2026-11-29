using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Ui;
using Xunit;

namespace UMBFY.Ecosystem.Portal.Tests;

public sealed class UiFormatTests
{
    [Theory]
    [InlineData("Demo User", "DU")]
    [InlineData("Ada", "A")]
    [InlineData("mary-jane watson", "MW")]
    [InlineData("ops@umbfy.local", "O")]
    [InlineData("", "?")]
    [InlineData(null, "?")]
    public void Initials(string? name, string expected) => Assert.Equal(expected, UiFormat.Initials(name));

    [Theory]
    [InlineData("PastDueSubscriptions", "Past due subscriptions")]
    [InlineData("OpenSupport", "Open support")]
    [InlineData("Healthy", "Healthy")]
    [InlineData(null, "")]
    public void Humanize(string? identifier, string expected) => Assert.Equal(expected, UiFormat.Humanize(identifier));

    [Theory]
    [InlineData("Active", UiStatus.Ok)]
    [InlineData("PastDue", UiStatus.Warn)]
    [InlineData("Expiring soon", UiStatus.Warn)]
    [InlineData("Revoked", UiStatus.Danger)]
    [InlineData("Trial", UiStatus.Info)]
    [InlineData("Closed", UiStatus.Neutral)]
    [InlineData("dead-letter", UiStatus.Danger)]
    [InlineData("Passed", UiStatus.Ok)]
    [InlineData("High", UiStatus.Danger)]
    [InlineData(null, UiStatus.Neutral)]
    public void Status_tone(string? status, string expected) => Assert.Equal(expected, UiStatus.Tone(status));

    [Theory]
    [InlineData(4900, "GBP", "£49")]
    [InlineData(1250, "gbp", "£12.50")]
    [InlineData(129900, "EUR", "€1,299")]
    [InlineData(999, "USD", "$9.99")]
    [InlineData(5000, "SEK", "50 SEK")]
    public void Money_keeps_two_decimals_unless_whole(long minor, string currency, string expected) =>
        Assert.Equal(expected, PortalMoneyDisplay.Format(minor, currency));

    [Theory]
    [InlineData(-1250, "GBP", "-£12.50")]
    [InlineData(-5000, "SEK", "-50 SEK")]
    [InlineData(0, "EUR", "€0")]
    [InlineData(1250, " ", "12.50")]
    [InlineData(1250, null, "12.50")]
    public void Ui_money_handles_edge_amounts_and_missing_currency(long minor, string? currency, string expected) =>
        Assert.Equal(expected, UiFormat.Money(minor, currency));

    [Fact]
    public void RelativeTime_formats_by_age()
    {
        DateTimeOffset now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        Assert.Equal("Never", UiFormat.RelativeTime(null, now));
        Assert.Equal("Just now", UiFormat.RelativeTime(now.AddSeconds(-20), now));
        Assert.Equal("1 minute ago", UiFormat.RelativeTime(now.AddMinutes(-1), now));
        Assert.Equal("3 hours ago", UiFormat.RelativeTime(now.AddHours(-3), now));
        Assert.Equal("Yesterday", UiFormat.RelativeTime(now.AddHours(-30), now));
        Assert.Equal("1 Nov 2026", UiFormat.RelativeTime(new DateTimeOffset(2026, 11, 1, 9, 0, 0, TimeSpan.Zero), now));
    }
}
