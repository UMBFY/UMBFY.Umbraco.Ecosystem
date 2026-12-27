using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.82: Feature Grid — Featured First leads for real, Minimal is a compact list, Bordered reads on dark.</summary>
public sealed class Sk082FeatureGridTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static string Render(string variant, int items, int columns = 3, int desktopColumns = 0) =>
        Renderer.RenderFeatureGrid(new(
            new FeatureGridContent(
                "Why us",
                [.. Enumerable.Range(1, items).Select(i => new FeatureItem("Feature " + i, "Text " + i, IconKey: "star"))],
                Columns: columns,
                DesktopColumns: desktopColumns),
            variant,
            "site:default",
            "umbfy-block umbfy-component--feature-grid umbfy-component--variant-" + variant));

    private static string FirstItem(string html)
    {
        int start = html.IndexOf("<div class=\"umbfy-feature-grid__item", html.IndexOf("umbfy-feature-grid__items", StringComparison.Ordinal) + 1, StringComparison.Ordinal);
        return html[start..html.IndexOf('>', start)];
    }

    [Theory]
    [InlineData(3, 3, 0, true)]
    [InlineData(5, 4, 0, true)]
    [InlineData(4, 4, 2, false)] // Grid Layout sets 2 columns on desktops: wide, not tall
    [InlineData(2, 3, 0, false)] // two features: the second sits beside the lead
    [InlineData(4, 2, 0, false)]
    public void FeaturedFirst_LeadsWithTheFirstFeature(int items, int columns, int desktopColumns, bool tall)
    {
        string first = FirstItem(Render("featured-first", items, columns, desktopColumns));

        Assert.Contains("umbfy-feature-grid__item--featured", first, StringComparison.Ordinal);
        Assert.Equal(tall, first.Contains("umbfy-feature-grid__item--featured-tall", StringComparison.Ordinal));
    }

    [Fact]
    public void FeaturedFirst_MarksOnlyTheFirstFeature_AndNothingWithOneFeature()
    {
        string html = Render("featured-first", 4);
        Assert.Single(html.Split("<div class=\"umbfy-feature-grid__item umbfy-feature-grid__item--featured ")[1..]);
        Assert.DoesNotContain("--featured", Render("featured-first", 1), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("icon-top")]
    [InlineData("icon-left")]
    [InlineData("bordered")]
    [InlineData("minimal")]
    public void OtherStyles_KeepTheirMarkup(string variant) =>
        Assert.DoesNotContain("--featured", Render(variant, 3), StringComparison.Ordinal);

    [Fact]
    public void Stylesheet_LaysOutEachStyle()
    {
        // Featured First: a tinted lead (from the text colour), wide and, when tall, two rows; the rest pack around it.
        Assert.Contains(".umbfy-feature-grid__items:has(> .umbfy-feature-grid__item--featured) { grid-auto-flow: dense; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-feature-grid__item--featured-tall { grid-row: span 2; }", Css, StringComparison.Ordinal);
        Assert.Contains("background: color-mix(in srgb, currentColor 6%, transparent)", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("variant-featured-first .umbfy-feature-grid__item:first-child", Css, StringComparison.Ordinal);
        // Bordered cards on a dark / image section stay readable.
        Assert.Contains(".umbfy-on-dark.umbfy-component--variant-bordered .umbfy-feature-grid__item", Css, StringComparison.Ordinal);
        // Icons take the section's text colour on dark / brand / image sections.
        Assert.Contains(":is(.umbfy-on-dark, .umbfy-has-bg-image) .umbfy-feature-grid__item:not(.umbfy-scheme, [class*=\"umbfy-cd--preset-\"]) .umbfy-feature-grid__icon { color: inherit; }", Css, StringComparison.Ordinal);
        // Icon Left / Minimal: no empty icon column for a feature without an icon.
        Assert.Contains(".umbfy-component--variant-icon-left .umbfy-feature-grid__item:has(> .umbfy-feature-grid__icon) { grid-template-columns: auto 1fr;", Css, StringComparison.Ordinal);
        Assert.Contains("variant-minimal .umbfy-feature-grid__item:has(> .umbfy-feature-grid__icon) { grid-template-columns: auto 1fr; }", Css, StringComparison.Ordinal);
        // Minimal no longer overrides an editor's Title Style size.
        Assert.Contains("variant-minimal .umbfy-feature-grid__title:not([class*=\"umbfy-type-\"])", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void Registry_DescribesEachStyle()
    {
        Dictionary<string, string> styles = FeatureGridComponent.Instance.SupportedVariants.ToDictionary(v => v.Id, v => v.Description);

        Assert.Equal(["icon-top", "icon-left", "bordered", "minimal", "featured-first"], styles.Keys);
        Assert.All(styles.Values, d => Assert.True(d.Length > 20, d));
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
