using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>2026-10-11 audit close-out (0.26.0): regressions the kit audit and accessibility sweep found.</summary>
public sealed class AuditCloseoutTests
{
    private static readonly string Public = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public");

    [Fact]
    public void MotionRuntime_ShowsEverythingToAutomatedBrowsers_UnlessATestOptsIn()
    {
        string js = File.ReadAllText(Path.Combine(Public, UmbfyMotion.ScriptFile));
        Assert.Contains("navigator.webdriver && !window.umbfyMotionInAutomation", js, StringComparison.Ordinal);

        // The guard runs before html.umbfy-motion-on is set, so no "before" state (opacity 0) ever applies.
        Assert.True(js.IndexOf("navigator.webdriver", StringComparison.Ordinal) < js.IndexOf("classList.add(\"umbfy-motion-on\")", StringComparison.Ordinal));
    }

    [Fact]
    public void TextOnBrandAndDarkSections_IsNeverDimmed()
    {
        string css = File.ReadAllText(Path.Combine(Public, "umbfy-site.css"));
        string[] selectors =
        [
            ".umbfy-on-dark .umbfy-lead",
            ".umbfy-component--cta-banner:not(.umbfy-has-bg) .umbfy-lead",
            ".umbfy-footer--cta-brand .umbfy-footer__cta-text",
            ".umbfy-newsletter--banner .umbfy-newsletter__description",
        ];
        foreach (Match rule in Regex.Matches(css, @"(?<selector>[^{}]+)\{(?<body>[^}]*)\}"))
        {
            if (selectors.Any(s => rule.Groups["selector"].Value.Contains(s, StringComparison.Ordinal)))
            {
                Assert.DoesNotContain("opacity", rule.Groups["body"].Value, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void Breadcrumbs_UseTheSecondaryTextColour()
    {
        string css = File.ReadAllText(Path.Combine(Public, "umbfy-site.css"));
        Match rule = Regex.Match(css, @"\.umbfy-breadcrumbs ol \{(?<body>[^}]*)\}");
        Assert.True(rule.Success);
        Assert.Contains("--umbfy-color-text-secondary", rule.Groups["body"].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void FeatureIcons_FollowCentredText()
    {
        string css = File.ReadAllText(Path.Combine(Public, "umbfy-site.css"));
        Assert.Matches(@":is\(\.umbfy-text-center, \.umbfy-text-end\):not\(\.umbfy-component--variant-icon-left\) \.umbfy-feature-grid__item > :is\(\.umbfy-feature-grid__icon, \.umbfy-badge\) \{ justify-self: center; \}", css);
    }

    [Fact]
    public void StatisticsInline_KeepsAFlexBasis_DespiteContainerQueries()
    {
        // container-type: inline-size on a flex item collapses width to 0 in Chromium unless a min basis is set.
        string css = File.ReadAllText(Path.Combine(Public, "umbfy-site.css"));
        Assert.Contains(".umbfy-stat { container-type: inline-size; min-inline-size: min(100%, 6.5rem); }", css, StringComparison.Ordinal);
        Assert.Contains(
            ".umbfy-component--statistics.umbfy-component--variant-inline .umbfy-stat { flex: 1 1 8rem; max-inline-size: 14rem; }",
            css,
            StringComparison.Ordinal);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }
}
