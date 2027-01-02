using System.Text.RegularExpressions;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Choices the editor offers must change the page. Measured in a browser over the Component Showcase on 2027-01-01:
/// Space inside did nothing on 24 components and Space between columns on 20, Hover on 11, and no Background colour
/// reached a hero with its own photo.
/// </summary>
public sealed class ComponentDesignReachTests
{
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("Client", "public", "umbfy-site.css");

    [Theory]
    [InlineData("density", ".umbfy-hero__inner", ".umbfy-cta-banner__inner", ".umbfy-case-study__item", ".umbfy-team__member", ".umbfy-faq__question",
        ".umbfy-schedule__session", ".umbfy-stat", ".umbfy-logo-cloud__item", ".umbfy-countdown__unit", ".umbfy-tabs__tab", ".umbfy-icon-list__item",
        ".umbfy-process__body", ".umbfy-site-map__item", ".umbfy-map__details", ".umbfy-code__pre", ".umbfy-gallery__caption", ".umbfy-text-section__body")]
    [InlineData("gap", ".umbfy-hero__inner", ".umbfy-cta-banner__inner", ".umbfy-gallery__list", ".umbfy-icon-list", ".umbfy-logo-cloud__list", ".umbfy-countdown__units",
        ".umbfy-process__list", ".umbfy-schedule__list", ".umbfy-faq__list", ".umbfy-site-map__list--level-1", ".umbfy-tabs--vertical", ".umbfy-map__layout", ".umbfy-content-media__grid")]
    [InlineData("hover", ".umbfy-hero__media", ".umbfy-content-media__media", ".umbfy-cta-banner__media", ".umbfy-map__canvas", ".umbfy-video-embed__media", ".umbfy-embed-frame",
        ".umbfy-code", ".umbfy-tabs__tab", ".umbfy-faq__item", ".umbfy-site-map__item")]
    public void Spacing_and_hover_reach_the_parts_of_every_component(string option, params string[] parts)
    {
        string rules = string.Join('\n', Css.Split('\n').Where(l => l.TrimStart().StartsWith("[class*=\"umbfy-cd--" + option + "-\"]", StringComparison.Ordinal)));
        Assert.All(parts, part => Assert.Contains(part, rules, StringComparison.Ordinal));
    }

    [Fact]
    public void The_editor_hides_the_same_choices_the_showcase_leaves_out()
    {
        string source = Read("Client", "src", "shared", "component-design.ts");
        Dictionary<string, string[]> lists = Regex.Matches(source, @"const (NO_\w+) = \[([^\]]*)\]")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value.Split(',').Select(v => v.Trim(' ', '"')).ToArray());
        Dictionary<string, string[]> editor = Regex.Matches(source, @"""([0-9a-f-]{36})"": (NO_\w+)")
            .ToDictionary(m => m.Groups[1].Value, m => lists[m.Groups[2].Value]);

        Assert.Equal(
            ComponentDesign.Unused.Values.Select(u => u.ContentType + " " + string.Join(',', u.Options.Select(o => char.ToLowerInvariant(o[0]) + o[1..]))).Order(),
            editor.Select(e => e.Key + " " + string.Join(',', e.Value)).Order());
    }

    [Theory]
    [InlineData("umbfy-scheme umbfy-scheme--brand umbfy-has-bg umbfy-on-dark", "", " umbfy-hero--tint", "")]
    [InlineData("umbfy-scheme umbfy-scheme--page umbfy-has-bg", "", " umbfy-hero--tint umbfy-light-media", "")]
    [InlineData("umbfy-has-bg umbfy-on-dark", "background-color:#123456;", " umbfy-hero--tint", "--umbfy-hero-tint:#123456;background-color:#123456;")]
    [InlineData("umbfy-has-bg", "background-color:#FDE68A;", " umbfy-hero--tint umbfy-light-media",
        "--umbfy-hero-tint:#FDE68A;background-color:#FDE68A;--umbfy-s-fg:var(--umbfy-scheme-light-fg, #0f172a);")]
    [InlineData("umbfy-has-bg umbfy-on-dark", "background-image:linear-gradient(90deg,red,blue);", " umbfy-hero--tint", "--umbfy-hero-tint:linear-gradient(90deg,red,blue);")]
    [InlineData("umbfy-section-style--x umbfy-section-colours", "", " umbfy-hero--tint umbfy-light-media", "")]
    // An overlay colour the editor picked wins; no colour at all keeps the ordinary dark layer; Transparent keeps the photo.
    [InlineData("umbfy-scheme umbfy-has-bg", "--umbfy-overlay-color:var(--x);", "", "--umbfy-overlay-color:var(--x);")]
    [InlineData("umbfy-component", "", "", "")]
    [InlineData("umbfy-bg-transparent", "background:transparent;", "", "")]
    public void A_background_colour_tints_a_heros_own_photo(string classes, string style, string added, string expected) =>
        Assert.Equal((added, expected), FoundationMarkupRenderer.TintHeroMedia(classes, style));

    [Fact]
    public void A_cancelled_delete_gives_the_reason_of_whoever_cancelled_it()
    {
        EventMessages messages = new();
        messages.Add(new EventMessage("Content Guard", "It is used elsewhere.", EventMessageType.Error));
        Assert.Equal("It is used elsewhere.", ShowcaseInstaller.Reasons(OperationResult.Cancel(messages)));
    }

    private static string Read(params string[] path) => File.ReadAllText(Path.Combine([Root, .. path])).ReplaceLineEndings("\n");

    private static string FindRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            string root = Path.Combine(dir.FullName, "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
            if (Directory.Exists(root))
            {
                return root;
            }
        }

        throw new DirectoryNotFoundException("The Starter Kit project was not found.");
    }
}
