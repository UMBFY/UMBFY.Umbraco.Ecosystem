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

    [Theory]
    // Indian grouping is 2,2,3 from the right, not 3,3,3. Twelve lakh is 12,00,000, and printing it
    // the Western way shows a different number to the people being charged.
    [InlineData(120000000, "₹12,00,000")]
    [InlineData(100000000, "₹10,00,000")]
    [InlineData(1000000, "₹10,000")]
    [InlineData(100000, "₹1,000")]
    [InlineData(99900, "₹999")]
    [InlineData(4999, "₹49.99")]
    [InlineData(0, "₹0")]
    [InlineData(-120000000, "-₹12,00,000")]
    public void Money_in_rupees_groups_the_Indian_way(long minor, string expected) =>
        Assert.Equal(expected, UiFormat.Money(minor, "INR"));

    [Fact]
    public void RelativeTime_gives_the_date_for_a_future_instant()
    {
        DateTimeOffset now = new(2026, 11, 29, 12, 0, 0, TimeSpan.Zero);

        // An expiry or a renewal is in the future. Every "ago" branch below the guard would read a
        // negative age as "Just now", which is worse than useless on a date that has not arrived.
        Assert.Equal("30 Nov 2026", UiFormat.RelativeTime(now.AddDays(1), now));
        Assert.Equal("29 Nov 2026", UiFormat.RelativeTime(now.AddMinutes(5), now));
    }

    [Theory]
    // The sync states of a plan price: a successful sync reads as success, not as nothing.
    [InlineData("Synced", UiStatus.Ok)]
    [InlineData("Pending", UiStatus.Warn)]
    [InlineData("Failed", UiStatus.Danger)]
    [InlineData("NotRequired", UiStatus.Neutral)]
    // An ended outcome is neutral rather than a fault, and both spellings of cancelled are mapped
    // so a display string never falls through to the default by accident.
    [InlineData("Refunded", UiStatus.Neutral)]
    [InlineData("Canceled", UiStatus.Neutral)]
    [InlineData("Cancelled", UiStatus.Neutral)]
    [InlineData("PartiallyRefunded", UiStatus.Warn)]
    [InlineData("Active", UiStatus.Ok)]
    [InlineData("Expired", UiStatus.Danger)]
    [InlineData(null, UiStatus.Neutral)]
    [InlineData("something we have never seen", UiStatus.Neutral)]
    public void Status_tones_cover_the_states_the_platform_actually_emits(string? status, string expected) =>
        Assert.Equal(expected, UiStatus.Tone(status));
}
