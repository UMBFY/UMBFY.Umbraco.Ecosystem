using System.Globalization;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.88: Statistics — six styles, numbers in the page language, Count Up, Grid Layout columns, buttons.</summary>
public sealed class Sk088StatisticsTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    private static readonly StatisticItem[] Figures =
    [
        new(1500, "Projects delivered", Suffix: "+"),
        new(98.5m, "Client satisfaction", Suffix: "%"),
        new(0, "Support", DisplayText: "24/7"),
        new(2.4m, "Raised", Prefix: "$", Suffix: "M"),
    ];

    private static string Stats(string variant, bool countUp = false, IReadOnlyList<StatisticItem>? items = null) =>
        Renderer.RenderStatistics(new(
            new StatisticsContent("By the numbers", items ?? Figures, "What our clients achieve.", CountUp: countUp),
            variant,
            "site:default",
            "umbfy-block umbfy-component--statistics umbfy-component--variant-" + variant,
            InstanceId: "b0123456789"));

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    private static T InCulture<T>(string name, Func<T> action)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Theory]
    [InlineData("grid", "grid")]
    [InlineData("Row", "inline")]
    [InlineData("Brand Band", "highlighted")]
    [InlineData("Side by Side", "split")]
    [InlineData("divided", "divided")]
    [InlineData("unknown", "grid")]
    [InlineData(null, "grid")]
    public void Normalize_AcceptsIdsAndDisplayNames(string? input, string expected) =>
        Assert.Equal(expected, StatisticsLayout.Normalize(input));

    [Theory]
    [InlineData("grid")]
    [InlineData("inline")]
    [InlineData("cards")]
    [InlineData("highlighted")]
    [InlineData("divided")]
    [InlineData("split")]
    public void EachStyle_MarksItsList(string variant) =>
        Assert.Contains($"<ul class=\"umbfy-statistics__list umbfy-statistics__list--{variant}\">", Stats(variant), StringComparison.Ordinal);

    [Fact]
    public void Numbers_UseThePageLanguage_WithGroupingAndTheirOwnDecimals()
    {
        Assert.Equal("1,500", MarketingValidation.FormatStatisticNumber(1500, CultureInfo.GetCultureInfo("en-US")));
        Assert.Equal("1.500", MarketingValidation.FormatStatisticNumber(1500, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("98,5", MarketingValidation.FormatStatisticNumber(98.5m, CultureInfo.GetCultureInfo("de-DE")));
        Assert.Equal("98.5", MarketingValidation.FormatStatisticNumber(98.5m, CultureInfo.GetCultureInfo("en-GB")));
        Assert.Equal("99.95", MarketingValidation.FormatStatisticNumber(99.95m, CultureInfo.GetCultureInfo("en-US")));
        Assert.Equal("6", MarketingValidation.FormatStatisticNumber(6m, CultureInfo.GetCultureInfo("en-US")));
        Assert.Equal(1, StatisticsLayout.Decimals(98.5m));
        Assert.Equal(0, StatisticsLayout.Decimals(1500m));
        Assert.Equal(2, StatisticsLayout.Decimals(99.95m));

        string html = InCulture("de-DE", () => Stats("grid"));
        Assert.Contains("data-umbfy-stat-value=\"1500\">1.500+</p>", html, StringComparison.Ordinal);
        Assert.Contains(">24/7</p>", html, StringComparison.Ordinal); // Display Text stays as typed
    }

    [Fact]
    public void WithoutCountUp_TheMarkupIsAPlainFigure()
    {
        string html = InCulture("en-US", () => Stats("grid"));
        Assert.Contains("<li class=\"umbfy-stat\"><p class=\"umbfy-stat__value\" data-umbfy-stat-value=\"1500\">1,500+</p><p class=\"umbfy-stat__label\">Projects delivered</p></li>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-count", html, StringComparison.Ordinal);
    }

    [Fact]
    public void CountUp_MarksNumericFigures_WithTargetDecimalsPrefixAndSuffix()
    {
        string html = InCulture("en-US", () => Stats("grid", countUp: true));
        Assert.Contains("data-umbfy-stat-value=\"1500\" data-umbfy-count data-umbfy-decimals=\"0\" data-umbfy-suffix=\"+\">1,500+</p>", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-stat-value=\"98.5\" data-umbfy-count data-umbfy-decimals=\"1\" data-umbfy-suffix=\"%\">98.5%</p>", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-count data-umbfy-decimals=\"1\" data-umbfy-prefix=\"$\" data-umbfy-suffix=\"M\">$2.4M</p>", html, StringComparison.Ordinal);
        // Display Text and zero never count.
        Assert.Contains("data-umbfy-stat-value=\"0\">24/7</p>", html, StringComparison.Ordinal);
        Assert.Equal(3, html.Split("data-umbfy-count ").Length - 1);
    }

    [Fact]
    public void CountUp_EncodesPrefixAndSuffix()
    {
        string html = Stats("grid", countUp: true, items: [new(5, "Odd", Prefix: "\"><script>", Suffix: "<b>")]);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-prefix=\"&quot;&gt;&lt;script&gt;\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void SideBySide_PutsTheIntroBesideTheFigures()
    {
        string html = Stats("split");
        int intro = At(html, "<div class=\"umbfy-statistics__intro\">");
        Assert.True(At(html, "<div class=\"umbfy-statistics__split\">") < intro);
        Assert.True(intro < At(html, "By the numbers") && At(html, "What our clients achieve.") < At(html, "umbfy-statistics__list"));
        Assert.DoesNotContain("umbfy-statistics__split", Stats("grid"), StringComparison.Ordinal);
    }

    [Fact]
    public void CountUpScript_IsShipped_LoadedOnPages_AndRespectsReducedMotion()
    {
        string script = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-stats.js");
        Assert.Contains("[data-umbfy-count]", script, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", script, StringComparison.Ordinal);
        Assert.Contains("IntersectionObserver", script, StringComparison.Ordinal);
        Assert.Contains("Intl.NumberFormat", script, StringComparison.Ordinal);
        Assert.Contains("el.textContent = final", script, StringComparison.Ordinal); // ends on the server's text
        Assert.Contains("aria-hidden", script, StringComparison.Ordinal);

        Assert.Contains("umbfy-stats.js", (Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs") + Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-enhance.js")), StringComparison.Ordinal);
        Assert.Contains("App_Plugins/UMBFY.StarterKit/umbfy-stats.js", Read("tests/StarterKit/CleanHost/Fixtures/expected-installed.json"), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_StylesTheNewStyles_GridLayoutColumns_AndCountUp()
    {
        // The Grid Layout selector lists every grid that follows it (more were added later, e.g. 0.91 Team).
        Assert.Contains(".umbfy-grid--fixed :is(.umbfy-feature-grid__items, .umbfy-card-grid__items, .umbfy-statistics__list", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-statistics__list--divided > .umbfy-stat + .umbfy-stat", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-statistics__split { display: grid;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-stat__value[data-umbfy-count] { font-variant-numeric: tabular-nums; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-statistics__intro > .umbfy-btn-group { order: 2; margin-top: 0; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-component--statistics > .umbfy-container > .umbfy-btn-group", Css, StringComparison.Ordinal); // buttons follow the section's alignment
    }

    [Fact]
    public void Schema_AddsButtonsCountUpAndGridLayout()
    {
        string design = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Design.cs");
        Assert.Contains("Prop(\"buttons\", \"Buttons\", buttonGroup, \"content\", \"Content\", 2, StatisticsButtonsHelp)", design, StringComparison.Ordinal);
        Assert.Contains("Prop(\"countUp\", \"Count Up\", dts.TrueFalse", design, StringComparison.Ordinal);
        string gridKeys = design.Split("private static readonly Guid[] GridSettingsKeys =")[1].Split(';')[0];
        Assert.Contains("ComponentSchemaAliases.StatisticsSettingsKey", gridKeys, StringComparison.Ordinal);
        Assert.Equal(
            ["grid", "inline", "cards", "highlighted", "divided", "split"],
            StatisticsComponent.Instance.SupportedVariants.Select(v => v.Id));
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
