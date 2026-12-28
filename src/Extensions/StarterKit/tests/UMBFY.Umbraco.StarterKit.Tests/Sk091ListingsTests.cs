using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.91: Team, Process, Case Studies and Page Listing — styles, new fields and the rules behind them.</summary>
public sealed class Sk091ListingsTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    private static string Classes(string component, string variant) => "umbfy-block umbfy-component--" + component + " umbfy-component--variant-" + variant;

    private static UmbfyLinkInput Link(string url, string? label = null) => new(label ?? url, Url: url);

    // ------------------------------------------------------------------ Team

    private static readonly TeamMember[] Members =
    [
        new("Ada Lovelace", "Founder", "Leads strategy.", "/media/ada.jpg", null, Link("/team/ada/", "Ada"),
            SocialLinks: [Link("https://www.linkedin.com/in/ada"), Link("https://x.com/ada"), Link("mailto:ada@example.com", "Email Ada"), Link("javascript:alert(1)")],
            PhotoWidth: 600, PhotoHeight: 750),
        new("Grace Hopper", "Engineering", null, "/media/grace.jpg", "Grace at her desk"),
        new("Alan Turing"),
    ];

    private static string Team(string variant, string shape = "square") =>
        Renderer.RenderTeam(new(new TeamContent("Meet the team", Members, null, "The people.", PhotoShape: shape), variant, "site:default", Classes("team", variant), InstanceId: "b1"));

    [Theory]
    [InlineData("Round Photos", "circle")]
    [InlineData("side by side", "split")]
    [InlineData("List", "list")]
    [InlineData("Featured First", "featured")]
    [InlineData("nonsense", "grid")]
    [InlineData(null, "grid")]
    public void Team_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, TeamLayout.Normalize(value));

    [Fact]
    public void Team_PhotoShape_DefaultsToSquare_AndRoundPhotosIsAlwaysRound()
    {
        Assert.Equal("square", TeamLayout.PhotoShape(null, "grid"));
        Assert.Equal("portrait", TeamLayout.PhotoShape("portrait", "list"));
        Assert.Equal("round", TeamLayout.PhotoShape("square", "circle"));
        Assert.Equal("umbfy-team__list umbfy-team__list--grid", TeamLayout.ListClasses("grid", "square"));
        Assert.Equal("umbfy-team__list umbfy-team__list--cards umbfy-team__list--round", TeamLayout.ListClasses("cards", "round"));
    }

    [Theory]
    [InlineData("https://www.linkedin.com/in/ada", "linkedin", "LinkedIn")]
    [InlineData("https://twitter.com/ada", "x", "X")]
    [InlineData("https://github.com/ada", "github", "GitHub")]
    [InlineData("https://m.youtube.com/@ada", "youtube", "YouTube")]
    [InlineData("https://bsky.app/profile/ada", "bluesky", "Bluesky")]
    [InlineData("mailto:ada@example.com", "email", "Email")]
    [InlineData("tel:+441234", "phone", "Phone")]
    [InlineData("https://notlinkedin.com/ada", "website", "Website")]
    [InlineData("/about/", "website", "Website")]
    public void Team_SocialPlatform_ComesFromTheAddress(string href, string id, string label) =>
        Assert.Equal((id, label), TeamLayout.SocialPlatform(href));

    [Fact]
    public void Team_Member_HasBodyLinksAndResponsivePhoto()
    {
        string html = Team("grid");
        Assert.Contains("<ul class=\"umbfy-team__list umbfy-team__list--grid\"", html);
        Assert.Contains("<div class=\"umbfy-team__body\">", html);
        Assert.Contains("width=\"600\" height=\"750\"", html); // the photo's own size
        Assert.Contains("alt=\"\"", html); // no alt of its own: decorative, the name is beside it
        Assert.Contains("alt=\"Grace at her desk\"", html);
        Assert.Contains("umbfy-team__link--linkedin\" href=\"https://www.linkedin.com/in/ada\"", html);
        Assert.Contains("aria-label=\"Ada Lovelace: LinkedIn\">LinkedIn</a>", html);
        Assert.Contains("aria-label=\"Ada Lovelace: Email Ada\">Email Ada</a>", html);
        Assert.DoesNotContain("javascript:", html); // unsafe links are dropped
        Assert.DoesNotContain("href=\"\"", html);
        Assert.Equal(1, html.Split("umbfy-team__links").Length - 1); // members without links get no list
    }

    [Fact]
    public void Team_SideBySide_PutsTheIntroInItsOwnColumn_AndShapeOnTheList()
    {
        string html = Team("split", "portrait");
        Assert.Contains("<div class=\"umbfy-team__split\"><div class=\"umbfy-team__intro\">", html);
        Assert.Contains("umbfy-team__list--split umbfy-team__list--portrait", html);
        Assert.True(html.IndexOf("umbfy-team__intro", StringComparison.Ordinal) < html.IndexOf("umbfy-team__list", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ Process

    private static readonly StepItem[] Steps =
    [
        new("Book a call", "Free, 20 minutes."),
        new("Get a plan", "Fixed price.", "file", "Day 2"),
        new("Launch"),
    ];

    private static string Process(string variant) =>
        Renderer.RenderProcess(new(new ProcessContent("How it works", Steps, null, "Three steps."), variant, "site:default", Classes("process", variant), InstanceId: "b2"));

    [Theory]
    [InlineData("Steps in a Row", "horizontal")]
    [InlineData("Timeline", "vertical")]
    [InlineData("Zigzag Timeline", "alternating")]
    [InlineData("Numbered List", "numbered")]
    [InlineData("whatever", "numbered")]
    public void Process_NormalizesIdsAndNames(string value, string expected) => Assert.Equal(expected, ProcessLayout.Normalize(value));

    [Fact]
    public void Process_ListCarriesStyleAndStepCount_IconStepsShowTheirLabelAboveTheTitle()
    {
        string html = Process("horizontal");
        Assert.Contains("<ol class=\"umbfy-process__list umbfy-process__list--horizontal\" style=\"--umbfy-steps:3\">", html);
        Assert.Contains("<span class=\"umbfy-process__marker\" aria-hidden=\"true\">1</span>", html);
        Assert.Contains("data-icon=\"file\"", html);
        Assert.Contains("<p class=\"umbfy-process__label\">Day 2</p>", html);
        Assert.Contains("<div class=\"umbfy-process__body\">", html);
        Assert.Contains("<div class=\"umbfy-process__split\">", Process("split"));
    }

    [Fact]
    public void Process_StepCount_IsCappedAtSix()
    {
        StepItem[] many = Enumerable.Range(1, 9).Select(i => new StepItem("Step " + i)).ToArray();
        string html = Renderer.RenderProcess(new(new ProcessContent("Steps", many), "horizontal", "site:default", Classes("process", "horizontal")));
        Assert.Contains("--umbfy-steps:6", html);
    }

    // ------------------------------------------------------------------ Case Studies

    private static readonly CaseStudyItem[] Projects =
    [
        new("Booking site", "Faster checkout.", "Website", "Physio", "/media/a.jpg", null, Link("/work/physio/", "Booking site"), Result: "+42% bookings", ImageWidth: 1600, ImageHeight: 900),
        new("Rebrand", "New identity.", "Branding", null, "/media/b.jpg"),
    ];

    private static string Work(string variant) =>
        Renderer.RenderCaseStudy(new(new CaseStudyContent("Work", Projects), variant, "site:default", Classes("case-study", variant), InstanceId: "b3"));

    [Theory]
    [InlineData("Text on Image", "overlay")]
    [InlineData("Alternating Rows", "alternating")]
    [InlineData("Carousel", "carousel")]
    [InlineData("other", "grid")]
    public void CaseStudies_NormalizesIdsAndNames(string value, string expected) => Assert.Equal(expected, CaseStudyLayout.Normalize(value));

    [Fact]
    public void CaseStudies_LinkedProjectIsWhollyClickable_AndShowsItsResult()
    {
        string html = Work("grid");
        Assert.Contains("<li class=\"umbfy-case-study__item umbfy-case-study__item--linked\">", html);
        Assert.Contains("<a href=\"/work/physio/\">Booking site</a>", html);
        Assert.Contains("<p class=\"umbfy-case-study__result\">+42% bookings</p>", html);
        Assert.Contains("width=\"1600\" height=\"900\"", html);
        Assert.Contains("<li class=\"umbfy-case-study__item\">", html); // the unlinked one
        Assert.Contains(".umbfy-case-study__item--linked .umbfy-case-study__title a::after", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void CaseStudies_Carousel_IsFocusableWithButtons()
    {
        string html = Work("carousel");
        Assert.Contains("<div class=\"umbfy-carousel\" data-umbfy-carousel>", html);
        Assert.Contains("tabindex=\"0\" aria-label=\"Case studies (scroll sideways)\"", html);
        Assert.Contains("data-umbfy-carousel-next aria-label=\"Next: Case studies\"", html);
        Assert.DoesNotContain("data-umbfy-carousel", Work("grid"));
    }

    // ------------------------------------------------------------------ Page Listing

    private static readonly CardItem[] Pages =
    [
        new("Five stretches", "No equipment needed.", "19 Oct 2026", ImageUrl: "/media/c1.svg", Link: Link("/news/stretches/", "Five stretches"), Date: new DateTime(2026, 10, 19)),
        new("Running season", "Build up gradually.", "4 Oct 2026", ImageUrl: "/media/c2.svg", Link: Link("/news/running/", "Running season"), Date: new DateTime(2026, 10, 4)),
        new("About us", "Who we are.", Link: Link("/about/", "About us")),
    ];

    private static string Listing(string variant, bool hideImages = false, bool hideDates = false, bool hideExcerpts = false) =>
        Renderer.RenderRelated(new(new RelatedContentSection("Latest", Pages, MaxItems: 6, HideImages: hideImages, HideDates: hideDates, HideExcerpts: hideExcerpts),
            variant, "site:default", Classes("related-content", variant), InstanceId: "b4"));

    [Theory]
    [InlineData("Cards", "standard")]
    [InlineData("Compact Cards", "compact")]
    [InlineData("Titles Only", "minimal")]
    [InlineData("Featured First", "featured")]
    [InlineData("other", "standard")]
    public void PageListing_NormalizesIdsAndNames(string value, string expected) => Assert.Equal(expected, PageListingLayout.Normalize(value));

    [Fact]
    public void PageListing_Order_FollowsTheChoice()
    {
        (string Title, DateTime? Date)[] pages = [("B", new DateTime(2026, 1, 2)), ("A", null), ("C", new DateTime(2026, 3, 1))];
        string Run(string sort) => string.Concat(PageListingLayout.Order(pages, sort, p => p.Date, p => p.Title).Select(p => p.Title));
        Assert.Equal("BAC", Run("auto")); // not every page has a date: page order
        Assert.Equal("CBA", Run("newest")); // undated pages last
        Assert.Equal("BCA", Run("oldest"));
        Assert.Equal("ABC", Run("title"));
        Assert.Equal("BAC", Run("tree"));
        (string Title, DateTime? Date)[] dated = [("B", new DateTime(2026, 1, 2)), ("C", new DateTime(2026, 3, 1))];
        Assert.Equal("CB", string.Concat(PageListingLayout.Order(dated, "auto", p => p.Date, p => p.Title).Select(p => p.Title))); // all dated: newest first
        Assert.Equal("auto", PageListingLayout.Sort("unknown"));
        Assert.Equal("title", PageListingLayout.Sort("A-Z"));
    }

    [Fact]
    public void PageListing_Cards_HaveDatesAsTimeAndCardMarkup()
    {
        string html = Listing("standard");
        Assert.Contains("data-umbfy-component=\"related-content\"", html);
        Assert.Contains("umbfy-related", html);
        Assert.Contains("<div class=\"umbfy-card-grid__items umbfy-page-listing__items umbfy-page-listing__items--standard\"", html);
        Assert.Contains("<time datetime=\"2026-10-19\">19 Oct 2026</time>", html);
        Assert.Contains("<a href=\"/news/stretches/\">Five stretches</a>", html);
        Assert.Contains("<p class=\"umbfy-page-listing__excerpt\">No equipment needed.</p>", html);
    }

    [Fact]
    public void PageListing_ListAndTitles_AreRows()
    {
        string list = Listing("list");
        Assert.Contains("<ul class=\"umbfy-page-listing__list\">", list);
        Assert.Contains("umbfy-page-listing__row umbfy-page-listing__row--image", list);
        Assert.Contains("<li class=\"umbfy-page-listing__row\">", list); // the page without an image

        string titles = Listing("minimal");
        Assert.Contains("<ul class=\"umbfy-page-listing__titles\">", titles);
        Assert.DoesNotContain("<img", titles); // Titles Only never shows images
        Assert.DoesNotContain("umbfy-page-listing__excerpt", titles);
    }

    [Fact]
    public void PageListing_HideSwitches_RemoveImagesDatesAndExcerpts()
    {
        string html = Listing("standard", hideImages: true, hideDates: true, hideExcerpts: true);
        Assert.DoesNotContain("<img", html);
        Assert.DoesNotContain("<time", html);
        Assert.DoesNotContain("umbfy-page-listing__excerpt", html);
        Assert.Contains("Five stretches", html);
    }

    // ------------------------------------------------------------------ registry, schema, stylesheet, picker

    [Fact]
    public void Registry_ListsEveryStyle_WithClearNames()
    {
        Assert.Equal(TeamLayout.Variants, TeamComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(ProcessLayout.Variants, ProcessComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(CaseStudyLayout.Variants, CaseStudyComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(PageListingLayout.Variants, RelatedContentComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("Page Listing", RelatedContentComponent.Instance.Name);
        foreach (var variant in TeamComponent.Instance.SupportedVariants.Concat(ProcessComponent.Instance.SupportedVariants)
                     .Concat(CaseStudyComponent.Instance.SupportedVariants).Concat(RelatedContentComponent.Instance.SupportedVariants))
        {
            Assert.True(variant.Description.Length > 20, variant.Id); // every style says what it is
        }
    }

    [Fact]
    public void Schema_AddsTheNewFieldsAdditively_AndGridLayout()
    {
        string listings = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Listings.cs");
        foreach (string alias in new[] { "buttons", "photoShape", "socialLinks", "result", "pages", "sortOrder", "hideImages", "hideDates", "hideExcerpts" })
        {
            Assert.Contains("Prop(\"" + alias + "\"", listings, StringComparison.Ordinal);
        }

        Assert.Contains("EnsureMissingPropertiesAsync", listings, StringComparison.Ordinal);
        Assert.Contains("\"UMBFY - Member Links\"", listings, StringComparison.Ordinal);
        string design = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Design.cs");
        string gridKeys = design.Split("private static readonly Guid[] GridSettingsKeys =")[1].Split(';')[0];
        foreach (string key in new[] { "TeamSettingsKey", "ProcessSettingsKey", "CaseStudySettingsKey", "RelatedContentSettingsKey" })
        {
            Assert.Contains(key, gridKeys, StringComparison.Ordinal);
        }

        Assert.Contains("await EnsureListingFieldsAsync(", design, StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_StylesEveryNewStyle()
    {
        foreach (string rule in new[]
                 {
                     ".umbfy-team__list--list", ".umbfy-team__split", ".umbfy-team__list--round .umbfy-team__photo img", ".umbfy-team__link",
                     ".umbfy-process__list--horizontal > .umbfy-process__step:not(:last-child)::after", ".umbfy-process__list--alternating::before",
                     ".umbfy-process__list--vertical > .umbfy-process__step:not(:last-child)::before", ".umbfy-case-study__list--carousel",
                     ".umbfy-case-study__result", ".umbfy-page-listing__row", ".umbfy-page-listing__titles", ".umbfy-page-listing__items--featured",
                 })
        {
            Assert.Contains(rule, Css, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("repeat(min(", Css, StringComparison.Ordinal); // min() is not a valid repeat() count
        Assert.Contains("align-content: start", Css.Split(".umbfy-process__step {")[1].Split('}')[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Picker_DrawsEveryStyle()
    {
        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        string picker = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/variant-picker.element.ts");
        foreach (string layout in new[] { "team-round", "team-list", "team-split", "steps-row", "steps-zigzag", "work-overlay", "work-carousel", "pages-list", "pages-titles", "pages-featured" })
        {
            Assert.Contains('"' + layout + '"', variants, StringComparison.Ordinal);
            Assert.Contains("data-layout=\"" + layout + "\"", picker, StringComparison.Ordinal);
        }

        Assert.Contains("PHOTO_SHAPES", Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/visual-choices.ts"), StringComparison.Ordinal);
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
