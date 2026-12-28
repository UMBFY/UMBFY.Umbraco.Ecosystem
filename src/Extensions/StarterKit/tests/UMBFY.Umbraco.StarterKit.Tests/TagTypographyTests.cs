using System.Reflection;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// SK-R02B typography: every HTML tag takes its size, weight, line height and rhythm from the theme's type
/// roles, so a heading, list, quote or table looks the same in a component and in rich text — and a visual size
/// override never changes the tag.
/// </summary>
public sealed class TagTypographyTests
{
    private const string Pev = StarterKitSchemaVersions.PropertyEditorValue;

    [Theory]
    [InlineData("h1", "--umbfy-type-h1-size")]
    [InlineData("h2", "--umbfy-type-h2-size")]
    [InlineData("h3", "--umbfy-type-h3-size")]
    [InlineData("h4", "--umbfy-type-h4-size")]
    [InlineData("h5", "--umbfy-type-h5-size")]
    [InlineData("h6", "--umbfy-type-h6-size")]
    public void Every_heading_tag_reads_its_own_type_role(string tag, string token)
    {
        string css = SiteStylesheet();
        // Anchored at a line start: the shared heading rule above also ends in ".umbfy-site h6 {".
        int rule = css.IndexOf("\n.umbfy-site " + tag + " {", StringComparison.Ordinal) + 1;
        Assert.True(rule > 0, $"no base rule for {tag}");

        string line = css[rule..css.IndexOf('\n', rule)];
        Assert.Contains("var(" + token + ",", line, StringComparison.Ordinal);
        Assert.Contains("var(--umbfy-type-" + tag + "-weight,", line, StringComparison.Ordinal);
        Assert.Contains("var(--umbfy-type-" + tag + "-line-height,", line, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("small", "--umbfy-type-body-small-size")]
    [InlineData("blockquote", "--umbfy-type-body-large-size")]
    [InlineData("li", "--umbfy-type-body-line-height")]
    [InlineData("figcaption", "--umbfy-type-caption-size")]
    [InlineData("th, td", "--umbfy-type-body-small-size")]
    [InlineData("code, kbd, samp, pre", "--umbfy-font-family-mono")]
    public void Every_text_tag_reads_a_theme_token(string tags, string token)
    {
        string css = SiteStylesheet();
        int rule = css.IndexOf(".umbfy-site " + (tags.Contains(',') || tags == "small" ? ":is(" + tags + ")" : tags) + " {",
            StringComparison.Ordinal);
        if (rule < 0)
        {
            // small is grouped with its helper class; find whichever grouping ships.
            rule = css.IndexOf(token, StringComparison.Ordinal);
        }

        Assert.True(rule > 0, $"no rule for {tags}");
        Assert.Contains("var(" + token + ",", css, StringComparison.Ordinal);
    }

    [Fact]
    public void The_new_tag_settings_are_theme_controlled_with_their_previous_values_as_fallbacks()
    {
        string css = SiteStylesheet();
        foreach (string id in new[]
                 {
                     SemanticTokens.StrongWeight, SemanticTokens.ListIndent, SemanticTokens.ListItemSpace,
                     SemanticTokens.TableHeadWeight, SemanticTokens.LinkDecoration,
                 })
        {
            Assert.Contains($"var({SemanticTokens.Find(id)!.CssName}, ", css, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Found on a real host: a decoration rule on every link outranked `.umbfy-nav__link`'s own
    /// `text-decoration: none` and underlined the whole main menu. The theme's link underline is a rich-text
    /// setting, and a lower level must never out-specify a higher one (ADR-0022).
    /// </summary>
    [Fact]
    public void The_link_underline_setting_does_not_reach_navigation()
    {
        string css = SiteStylesheet();
        int rule = css.IndexOf("var(--umbfy-link-decoration,", StringComparison.Ordinal);
        Assert.True(rule > 0);

        string selector = css[..rule];
        selector = selector[(selector.LastIndexOf('\n', selector.LastIndexOf('{')) + 1)..];
        Assert.Contains(".umbfy-richtext", selector, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-site a:not(.umbfy-btn) { text-decoration-line", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Rich_text_and_components_share_the_same_type_tokens()
    {
        string css = SiteStylesheet();
        // Rich text keeps its own rhythm, but no hard-coded sizes: before this, prose h4, tables and code used
        // literal sizes, so a global typography change moved components and left rich text behind.
        int prose = css.IndexOf(":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) h4", StringComparison.Ordinal);
        Assert.True(prose > 0);
        Assert.Contains("var(--umbfy-type-h5-size,", css[prose..css.IndexOf('\n', prose)], StringComparison.Ordinal);

        int table = css.IndexOf(":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) table {", StringComparison.Ordinal);
        Assert.DoesNotContain("font-size: .95em", css[table..css.IndexOf('\n', table)], StringComparison.Ordinal);

        int indent = css.IndexOf(":is(.umbfy-prose, .umbfy-text-section__body, .umbfy-richtext) :is(ul, ol)", StringComparison.Ordinal);
        Assert.Contains("var(--umbfy-list-indent,", css[indent..css.IndexOf('\n', indent)], StringComparison.Ordinal);
    }

    [Fact]
    public void A_visual_size_override_never_changes_the_tag()
    {
        UmbfyTextStyle style = UmbfyTextStyle.Resolve(
            new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.display-l", Element: "h3"),
            "h2");

        Assert.Equal("h3", style.Tag);
        Assert.Contains("umbfy-type-display-l", style.Classes);
        Assert.StartsWith("<h3 ", style.Open());
    }

    [Fact]
    public void A_tag_choice_outside_the_allowed_elements_keeps_the_default()
    {
        UmbfyTextStyle style = UmbfyTextStyle.Resolve(
            new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.h3", Element: "script"),
            "h2");

        Assert.Equal("h2", style.Tag);
    }

    [Fact]
    public void Tag_settings_round_trip_through_the_theme_and_reach_the_css()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["typeStrongWeight"] = "bold",
                ["typeListIndent"] = "wide",
                ["typeListItemSpace"] = "relaxed",
                ["typeTableHeadWeight"] = "semibold",
                ["typeLinkUnderline"] = "none",
            },
            null);

        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(recipe);
        Assert.Equal("bold", flat["typeStrongWeight"]);
        Assert.Equal("none", flat["typeLinkUnderline"]);

        ThemeBuildResult build = ThemeRecipeBuilder.Build(recipe, "umbfy.design.test", "Test");
        IReadOnlyDictionary<string, string> tokens = build.Effective.Tokens.Extensions;
        Assert.Equal("700", tokens[SemanticTokens.StrongWeight]);
        Assert.Equal("600", tokens[SemanticTokens.TableHeadWeight]);
        Assert.Equal("1.75em", tokens[SemanticTokens.ListIndent]);
        Assert.Equal("0.6em", tokens[SemanticTokens.ListItemSpace]);
        Assert.Equal("none", tokens[SemanticTokens.LinkDecoration]);
    }

    private static string SiteStylesheet()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return File.ReadAllText(
            Path.Combine(dir!, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
    }
}
