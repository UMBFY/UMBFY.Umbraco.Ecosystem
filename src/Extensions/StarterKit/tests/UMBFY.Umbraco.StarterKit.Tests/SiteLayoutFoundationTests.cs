using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105 frontend pass: the base text rules of umbfy-site.css must never outrank a component's own class. At class
/// plus element specificity the list indent beat `.umbfy-social { padding: 0 }` and nine other component lists, and
/// the list-item rhythm pushed every item but the first out of line in header, footer and legal rows.
/// </summary>
public sealed class SiteLayoutFoundationTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(
        Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    [Fact]
    public void Base_list_rules_sit_at_element_specificity()
    {
        Assert.Contains(":where(.umbfy-site) :is(ul, ol) { padding-inline-start", Css, StringComparison.Ordinal);
        Assert.Contains(":where(.umbfy-site) :is(ul, ol):last-child", Css, StringComparison.Ordinal);
        Assert.DoesNotMatch(new Regex(@"^\.umbfy-site :is\(ul, ol\) \{", RegexOptions.Multiline), Css);
    }

    [Fact]
    public void List_item_rhythm_applies_only_to_text_lists_and_named_vertical_lists()
    {
        Assert.DoesNotMatch(new Regex(@"^\.umbfy-site li \+ li", RegexOptions.Multiline), Css);
        Assert.Contains(".umbfy-site :is(ul, ol):not([class]):not(nav :is(ul, ol)) > li + li", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_countdown_stays_on_one_row_above_phone_width()
    {
        Assert.Contains(".umbfy-countdown__units { display: flex; flex-wrap: nowrap;", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void The_footer_keeps_no_empty_band_under_the_copyright_on_desktop()
    {
        Assert.Contains(
            "  .umbfy-js .umbfy-footer__bottom {\n    padding-bottom: 0;\n    padding-inline-end: max(0px, 4.25rem",
            Css,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Headings_fall_back_to_their_scale_tracking_and_running_text_wraps_pretty()
    {
        for (int level = 1; level <= 6; level++)
        {
            Assert.Contains($"letter-spacing: var(--umbfy-type-h{level}-tracking, var(--umbfy-heading-letter-spacing, var(--umbfy-type-h{level}-letter-spacing, normal)));", Css, StringComparison.Ordinal);
        }

        Assert.Contains(":where(.umbfy-site) :where(p, li, dd, blockquote, figcaption) { text-wrap: pretty; }", Css, StringComparison.Ordinal);
        Assert.Contains("-webkit-font-smoothing: antialiased;", Css, StringComparison.Ordinal);
    }

    /// <summary>
    /// A long menu in a narrow container broke labels ("Case / studies") and the header button. Labels and buttons
    /// never wrap; the script narrows the gap (--tight), then moves the menu behind the menu button (--collapsed).
    /// </summary>
    [Fact]
    public void A_header_that_does_not_fit_tightens_then_collapses_instead_of_breaking_labels()
    {
        Assert.Contains(".umbfy-header__inner > .umbfy-header__cta .umbfy-btn { white-space: nowrap; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--header.umbfy-header--tight { --umbfy-header-menu-gap:", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--header.umbfy-header--collapsed .umbfy-header__inner > .umbfy-nav { display: none; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--header.umbfy-header--collapsed .umbfy-header__menu-toggle { display: inline-flex;", Css, StringComparison.Ordinal);

        string js = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-mobile-nav.js"));
        int tight = js.IndexOf("header.classList.add(\"umbfy-header--tight\")", StringComparison.Ordinal);
        int collapsed = js.IndexOf("header.classList.add(\"umbfy-header--collapsed\")", StringComparison.Ordinal);
        Assert.True(tight > 0 && collapsed > tight, "the header tightens before it collapses");
        Assert.Contains("header.classList.remove(\"umbfy-header--tight\", \"umbfy-header--collapsed\")", js, StringComparison.Ordinal);
    }

    [Fact]
    public void A_sticky_header_without_a_shadow_setting_lifts_once_scrolled()
    {
        Assert.Contains(".umbfy-component--header.umbfy-header--stuck:not([class*=\"umbfy-header--shadow-\"], .umbfy-component--variant-floating, .umbfy-header--transparent)", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-card:is(:hover, :focus-within) .umbfy-card__title a { text-decoration: underline;", Css, StringComparison.Ordinal);
    }

    /// <summary>
    /// Split heroes spanned "1 / span 6" rows: with three text items the empty rows still added their gaps (about
    /// 96px under the hero) and a taller image pushed the text to the top.
    /// </summary>
    [Fact]
    public void Split_heroes_centre_text_against_media_without_empty_row_gaps()
    {
        const string inner = ".umbfy-component--hero:is(.umbfy-component--variant-split-left, .umbfy-component--variant-split-right, .umbfy-component--variant-app-mock).umbfy-hero--has-media .umbfy-hero__inner";
        Assert.Contains(inner + " { grid-template-rows: minmax(0, 1fr) repeat(8, auto) minmax(0, 1fr); row-gap: 0; }", Css, StringComparison.Ordinal);
        Assert.Contains(inner + " > .umbfy-hero__media { grid-row: 1 / -1; }", Css, StringComparison.Ordinal);
        for (int k = 1; k <= 8; k++)
        {
            Assert.Contains($"{inner} > :nth-child({k} of :not(.umbfy-hero__media)) {{ grid-row: {k + 1}; }}", Css, StringComparison.Ordinal);
        }

        Assert.Contains(inner + " > :not(.umbfy-hero__media) ~ :not(.umbfy-hero__media) { margin-top: var(--umbfy-space-8, 2rem) !important; }", Css, StringComparison.Ordinal);
        Assert.Contains("@media (max-width: 39.99rem) { .umbfy-component--hero { padding-block: var(--umbfy-block-pad, var(--umbfy-space-12, 3rem)); } }", Css, StringComparison.Ordinal);
    }

    private static string Root()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
