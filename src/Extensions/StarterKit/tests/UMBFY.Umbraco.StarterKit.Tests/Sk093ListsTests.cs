using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.93: Icon List, Countdown and Schedule — styles, new fields and the rules behind them; Tabs intro style.</summary>
public sealed class Sk093ListsTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    private static readonly UmbfyButtonGroup Buttons = new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator())
        .Resolve([new UmbfyButtonInput(new UmbfyLinkInput("Get tickets", Url: "/tickets/"))]);

    private static string Classes(string component, string variant) => "umbfy-block umbfy-component--" + component + " umbfy-component--variant-" + variant;

    // ------------------------------------------------------------------ Icon List

    private static readonly FeatureItem[] Items =
    [
        new("Fast setup", "Live in a day.", "rocket"),
        new("Secure", "Encrypted at rest.", "shield", new UmbfyLinkInput("Security", Url: "/security/"), "New"),
        new("Support"),
    ];

    private static string IconList(string variant, string style = "plain") =>
        Renderer.RenderIconList(new(new IconListContent("Why us", Items, "Three reasons.", Buttons: Buttons, IconStyle: style, Columns: 4),
            variant, "site:default", Classes("icon-list", variant), InstanceId: "i1"));

    [Theory]
    [InlineData("Two Column", "two-column")]
    [InlineData("Chips", "inline")]
    [InlineData("Icon Grid", "grid")]
    [InlineData("Divided Rows", "divided")]
    [InlineData("side by side", "split")]
    [InlineData("nonsense", "vertical")]
    [InlineData(null, "vertical")]
    public void IconList_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, IconListLayout.Normalize(value));

    [Theory]
    [InlineData("vertical")]
    [InlineData("two-column")]
    [InlineData("inline")]
    [InlineData("checklist")]
    [InlineData("grid")]
    [InlineData("divided")]
    [InlineData("split")]
    public void IconList_EveryStyle_RendersItems_IntroAndButtons(string variant)
    {
        string html = IconList(variant);
        Assert.Contains("umbfy-icon-list umbfy-icon-list--" + variant, html, StringComparison.Ordinal);
        Assert.Equal(3, html.Split("<li class=\"umbfy-icon-list__item").Length - 1);
        Assert.Contains("Three reasons.", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/tickets/\"", html, StringComparison.Ordinal);
        Assert.Contains("style=\"--umbfy-cols:4\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void IconList_SideBySide_PutsIntroAndButtonsBesideTheItems()
    {
        string html = IconList("split");
        Assert.Contains("<div class=\"umbfy-icon-list__split\"><div class=\"umbfy-icon-list__intro\">", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("href=\"/tickets/\"", StringComparison.Ordinal) < html.IndexOf("<ul", StringComparison.Ordinal));
        Assert.DoesNotContain("umbfy-icon-list__split", IconList("vertical"), StringComparison.Ordinal);
    }

    [Fact]
    public void IconList_IconStyle_CircleOrSquare_ExceptChecklistAndChips()
    {
        Assert.Contains("umbfy-icon-list--icon-circle", IconList("vertical", "circle"), StringComparison.Ordinal);
        Assert.Contains("umbfy-icon-list--icon-square", IconList("grid", "square"), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-icon-list--icon-", IconList("vertical"), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-icon-list--icon-", IconList("checklist", "circle"), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-icon-list--icon-", IconList("inline", "square"), StringComparison.Ordinal);
        Assert.Equal("plain", IconListLayout.IconStyle("hexagon", "vertical"));
        Assert.Contains("<span class=\"umbfy-icon-list__icon\" aria-hidden=\"true\"><span data-icon=\"rocket\"></span></span>", IconList("vertical"), StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-badge\">New</span>", IconList("vertical"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ Countdown

    private static string Countdown(string variant, DateTimeOffset target, string units = "all", string ended = "message", string? message = "We're live!") =>
        Renderer.RenderCountdown(new(new CountdownContent("Launch", target, Description: "Doors open soon.", ExpiredMessage: message,
            Buttons: Buttons, Units: units, WhenEnded: ended), variant, "site:default", Classes("countdown", variant), InstanceId: "c1"));

    [Theory]
    [InlineData("Large Numbers", "stacked")]
    [InlineData("Banner", "banner")]
    [InlineData("side by side", "split")]
    [InlineData("nonsense", "stacked")]
    public void Countdown_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, CountdownLayout.Normalize(value));

    [Theory]
    [InlineData(90061, "all", "days=1,hours=1,minutes=1,seconds=1")]
    [InlineData(90061, "no-seconds", "days=1,hours=1,minutes=1")]
    [InlineData(3570, "no-seconds", "days=0,hours=0,minutes=59")]
    [InlineData(30, "no-seconds", "days=0,hours=0,minutes=1")] // the last minute never reads 0 m
    [InlineData(90061, "days-hours", "days=1,hours=1")]
    [InlineData(277200, "days", "days=3")] // 3 days 5 hours: 3, not 4
    [InlineData(3600, "days", "days=1")] // the last day says 1, never 0
    [InlineData(864000, "days", "days=10")]
    [InlineData(0, "all", "days=0,hours=0,minutes=0,seconds=0")]
    public void Countdown_SplitsTheTimeLeft_InTheChosenUnits(int seconds, string units, string expected)
    {
        IReadOnlyDictionary<string, long> values = CountdownLayout.Split(TimeSpan.FromSeconds(seconds), units);
        Assert.Equal(expected, string.Join(',', values.Select(kv => kv.Key + "=" + kv.Value)));
    }

    [Fact]
    public void Countdown_ShowsOnlyTheChosenUnits_AndTheEndDateForScreenReaders()
    {
        DateTimeOffset target = DateTimeOffset.UtcNow.AddDays(3).AddHours(5);
        string html = Countdown("stacked", target, "days-hours");
        Assert.Contains("data-unit=\"days\"", html, StringComparison.Ordinal);
        Assert.Contains("data-unit=\"hours\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-unit=\"minutes\"", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-countdown-units=\"days-hours\"", html, StringComparison.Ordinal);
        Assert.Contains("role=\"timer\"", html, StringComparison.Ordinal);
        // The timer role sits on the countdown, never on the <ul>: there it would take the list role away from the
        // unit <li> elements (axe "listitem", WCAG 1.3.1).
        Assert.Contains("<ul class=\"umbfy-countdown__units\" data-umbfy-countdown-list", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<ul class=\"umbfy-countdown__units\" role=", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-visually-hidden\">Ends <time datetime=\"" + target.ToString("yyyy-MM-ddTHH:mm:ssZ", System.Globalization.CultureInfo.InvariantCulture), html, StringComparison.Ordinal);
        Assert.Contains("href=\"/tickets/\"", html, StringComparison.Ordinal);
        // The message is ready (hidden) so the script can show it at the end.
        Assert.Contains("<p class=\"umbfy-countdown__expired\" data-umbfy-countdown-expired hidden>We&#39;re live!</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Countdown_WhenItEnds_MessageZerosOrHide()
    {
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-5);
        string message = Countdown("stacked", past);
        Assert.Contains("data-umbfy-countdown-expired>We&#39;re live!</p>", message, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-countdown-list hidden", message, StringComparison.Ordinal);

        string zeros = Countdown("stacked", past, ended: "zeros");
        Assert.DoesNotContain("data-umbfy-countdown-expired", zeros, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-countdown-value>00</span>", zeros, StringComparison.Ordinal);

        // "Show the message" without a message keeps the zeros.
        Assert.DoesNotContain("data-umbfy-countdown-expired", Countdown("stacked", past, message: null), StringComparison.Ordinal);

        Assert.Contains("data-umbfy-countdown-hide", Countdown("stacked", DateTimeOffset.UtcNow.AddDays(1), ended: "hide"), StringComparison.Ordinal);
        Assert.Equal("message", CountdownLayout.WhenEnded("explode"));
        Assert.Equal("all", CountdownLayout.Units(null));
    }

    [Fact]
    public void Countdown_BannerAndSideBySide_PutTheTextBesideTheTimer_OthersCentreTheHeading()
    {
        DateTimeOffset target = DateTimeOffset.UtcNow.AddDays(2);
        foreach (string variant in new[] { "banner", "split" })
        {
            string html = Countdown(variant, target);
            Assert.Contains("<div class=\"umbfy-countdown__split umbfy-countdown__split--" + variant + "\"><div class=\"umbfy-countdown__intro\">", html, StringComparison.Ordinal);
            Assert.Contains("umbfy-countdown umbfy-countdown--" + variant, html, StringComparison.Ordinal);
            Assert.DoesNotContain("umbfy-heading--align-center", html, StringComparison.Ordinal);
        }

        Assert.Contains("umbfy-heading--align-center", Countdown("stacked", target), StringComparison.Ordinal);
        // Buttons follow the centred timer (unless the section is aligned Start / End).
        Assert.Contains("umbfy-btn-group--align-center", Countdown("stacked", target), StringComparison.Ordinal);
    }

    [Fact]
    public void CountdownScript_MatchesTheServerRounding_AndHandlesTheEnd()
    {
        string script = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-countdown.js");
        foreach (string part in new[] { "\"no-seconds\"", "\"days-hours\"", "shown.every((unit) => out[unit] === 0)", "data-umbfy-countdown-hide", "data-umbfy-countdown-list", "section.hidden = true" })
        {
            Assert.Contains(part, script, StringComparison.Ordinal);
        }
    }

    // ------------------------------------------------------------------ Schedule

    private static readonly ScheduleSession[] Sessions =
    [
        new("Welcome", "Day one", "9:00", "Coffee and badges.", Location: "Main hall"),
        new("Keynote", "Day one", "9:30 – 10:30", Speaker: "Ada Lovelace", SpeakerPhotoUrl: "/media/ada.jpg", Tag: "Keynote", Link: new UmbfyLinkInput("Keynote", Url: "/sessions/keynote/")),
        new("Workshops", "day one ", "11:00", Tag: "Workshop"),
        new("Closing", "Day two", "17:00"),
    ];

    private static string Schedule(string variant, IReadOnlyList<ScheduleSession>? sessions = null) =>
        Renderer.RenderSchedule(new(new ScheduleContent("Agenda", sessions ?? Sessions, Buttons: Buttons), variant, "site:default", Classes("schedule", variant), InstanceId: "s1"));

    [Theory]
    [InlineData("By Day", "days")]
    [InlineData("Day Tabs", "days")]
    [InlineData("Timeline", "timeline")]
    [InlineData("nonsense", "list")]
    public void Schedule_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, ScheduleLayout.Normalize(value));

    [Fact]
    public void Schedule_GroupsByDay_InFirstSeenOrder_IgnoringCaseAndSpaces()
    {
        var days = ScheduleLayout.Days(Sessions);
        Assert.Equal(["Day one", "Day two"], days.Select(d => d.Day));
        Assert.Equal(3, days[0].Sessions.Count);
        Assert.Equal((3, 4), ScheduleLayout.HeadingLevels(2, dayHeadings: true));
        Assert.Equal((3, 3), ScheduleLayout.HeadingLevels(2, dayHeadings: false));
        Assert.Equal((6, 6), ScheduleLayout.HeadingLevels(6, dayHeadings: true));
    }

    [Theory]
    [InlineData("list")]
    [InlineData("cards")]
    [InlineData("compact")]
    [InlineData("timeline")]
    public void Schedule_EveryStyleShowsDayHeadings_WhenThereAreSeveralDays(string variant)
    {
        string html = Schedule(variant);
        Assert.Contains("<h3 class=\"umbfy-schedule__day\">Day one</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<h3 class=\"umbfy-schedule__day\">Day two</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<h4 class=\"umbfy-schedule__title\">Welcome</h4>", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-schedule__list umbfy-schedule__list--" + variant, html, StringComparison.Ordinal);
        Assert.Contains("href=\"/tickets/\"", html, StringComparison.Ordinal);

        // One day: no day heading, sessions one level below the section heading.
        string single = Schedule(variant, [new ScheduleSession("Only", "Day one", "9:00")]);
        Assert.DoesNotContain("umbfy-schedule__day", single, StringComparison.Ordinal);
        Assert.Contains("<h3 class=\"umbfy-schedule__title\">Only</h3>", single, StringComparison.Ordinal);
    }

    [Fact]
    public void Schedule_DayTabs_OneTabPerDay_LabelledByTheHeading()
    {
        string html = Schedule("days");
        Assert.Contains("<div role=\"tablist\" class=\"umbfy-schedule__days\" aria-label=\"Agenda\">", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("role=\"tab\"").Length - 1);
        Assert.Contains("role=\"tabpanel\" id=\"umbfy-s1-panel-1\" aria-labelledby=\"umbfy-s1-day-1\" tabindex=\"0\" hidden", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-schedule__day\"", html, StringComparison.Ordinal);
        // One day only: no tabs to switch.
        Assert.DoesNotContain("role=\"tablist\"", Schedule("days", [new ScheduleSession("Only", "Day one")]), StringComparison.Ordinal);
    }

    [Fact]
    public void Schedule_Session_TagLocationLinkAndSpeaker()
    {
        string html = Schedule("list");
        Assert.Contains("<p class=\"umbfy-schedule__tag\"><span class=\"umbfy-badge\">Keynote</span></p>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-schedule__location\">Main hall</p>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/sessions/keynote/\"", html, StringComparison.Ordinal);
        Assert.Contains("alt=\"\"", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-schedule__time\">9:30 – 10:30</div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<time class=\"umbfy-schedule__time\"", html, StringComparison.Ordinal); // free text is not a <time>
    }

    // ------------------------------------------------------------------ Schema, CSS, picker, registry

    [Fact]
    public void Schema_AddsTheNewFieldsAdditively_AndRestoresTabsIntroStyle()
    {
        string lists = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Lists.cs");
        foreach (string part in new[]
                 {
                     "Prop(\"iconStyle\", \"Icon Style\", iconStyle", "visual: \"icon-style\"", "Prop(\"units\", \"Units\", units", "Prop(\"whenEnded\", \"When It Ends\", ended",
                     "Prop(\"tag\", \"Tag\", dts.TextBox", "Prop(\"location\", \"Location\", dts.TextBox", "Prop(\"link\", \"Link\", dts.SingleLink",
                 })
        {
            Assert.Contains(part, lists, StringComparison.Ordinal);
        }

        Assert.Equal(3, lists.Split("Prop(\"buttons\", \"Buttons\", buttonGroup").Length - 1); // icon list, countdown, schedule
        string design = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Design.cs");
        Assert.Contains("ComponentSchemaAliases.IconListSettingsKey", design.Split("private static readonly Guid[] GridSettingsKeys =")[1].Split(';')[0], StringComparison.Ordinal);
        Assert.Empty(Components.Schema.StarterKitComponentSchemaInstaller.NoIntroSettingsKeys);
        Assert.Contains("EnsureListFieldsAsync(dts, buttonGroup", design, StringComparison.Ordinal);
    }

    [Fact]
    public void Css_HasEveryStyle()
    {
        foreach (string rule in new[]
                 {
                     ".umbfy-icon-list--grid > li", ".umbfy-icon-list--divided > li", ".umbfy-icon-list__split", ".umbfy-icon-list--icon-circle .umbfy-icon-list__icon",
                     ".umbfy-icon-list:is(.umbfy-icon-list--two-column, .umbfy-icon-list--grid)",
                     ".umbfy-countdown__split--banner", ".umbfy-countdown--split .umbfy-countdown__unit", ".umbfy-countdown--cards .umbfy-countdown__unit",
                     ".umbfy-countdown :is(.umbfy-countdown__units, .umbfy-countdown__expired)[hidden] { display: none; }",
                     ".umbfy-schedule__day", ".umbfy-schedule__list--timeline::before", ".umbfy-schedule__location", ".umbfy-schedule__list--cards .umbfy-schedule__session",
                 })
        {
            Assert.Contains(rule, Css, StringComparison.Ordinal);
        }

        foreach (string old in new[] { "umbfy-component--icon-list.umbfy-component--variant", "umbfy-component--countdown.umbfy-component--variant", "umbfy-component--schedule.umbfy-component--variant" })
        {
            Assert.DoesNotContain(old, Css, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Picker_DrawsEveryStyle_AndTheIconStyles()
    {
        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        string picker = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/variant-picker.element.ts");
        foreach (string layout in new[]
                 {
                     "icons-list", "icons-columns", "icons-chips", "icons-check", "icons-grid", "icons-divided", "icons-split",
                     "timer-large", "timer-inline", "timer-cards", "timer-minimal", "timer-banner", "timer-split",
                     "agenda-list", "agenda-tabs", "agenda-cards", "agenda-compact", "agenda-timeline",
                 })
        {
            Assert.Contains('"' + layout + '"', variants, StringComparison.Ordinal);
            Assert.True(
                picker.Contains("data-layout=\"" + layout + "\"", StringComparison.Ordinal) ||
                picker.Contains("data-layout^=\"" + layout.Split('-')[0] + "-\"", StringComparison.Ordinal),
                layout);
        }

        Assert.Contains("ICON_STYLES", Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/visual-choices.ts"), StringComparison.Ordinal);
    }

    [Fact]
    public void Registry_ListsTheNewStyles()
    {
        Assert.Equal(IconListLayout.Variants, IconListComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(CountdownLayout.Variants, CountdownComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(ScheduleLayout.Variants, ScheduleComponent.Instance.SupportedVariants.Select(v => v.Id));
    }

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Root, relative));

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
