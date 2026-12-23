using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433, the P0 motion criteria: the effects that shipped keep working, keyboard users get the same
/// feedback as mouse users, reduced motion is honoured, nothing is hidden without JavaScript and nothing in the
/// motion layer moves the layout. These lock behaviour that already exists; none of it is new.
/// </summary>
public sealed partial class EffectsMotionP0Tests
{
    private static readonly string Public =
        Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public");

    private static string Css() => File.ReadAllText(Path.Combine(Public, "umbfy-site.css"));

    private static string Js() => File.ReadAllText(Path.Combine(Public, UmbfyMotion.ScriptFile));

    // ------------------------------------------------------------------ keyboard parity

    [Fact]
    public void Every_hover_effect_answers_keyboard_focus_too()
    {
        string css = Css();
        int mouseOnly = 0;

        foreach (Match rule in HoverRule().Matches(css))
        {
            string selector = rule.Groups["selector"].Value;
            if (!selector.Contains("umbfy-cd--hover-", StringComparison.Ordinal))
            {
                // Ordinary link and control hovers are not design effects; their focus styling is the focus ring.
                continue;
            }

            // A rule that reacts to the pointer must react to focus as well, or a keyboard user never sees it.
            if (selector.Contains(":hover", StringComparison.Ordinal) &&
                !selector.Contains(":focus-within", StringComparison.Ordinal) &&
                !selector.Contains(":focus-visible", StringComparison.Ordinal) &&
                !selector.Contains(":focus", StringComparison.Ordinal))
            {
                mouseOnly++;
            }
        }

        Assert.Equal(0, mouseOnly);
    }

    [Fact]
    public void Every_hover_value_has_a_rule_that_reacts_to_focus()
    {
        string css = Css();

        foreach (string value in ComponentDesign.Choices["Hover"])
        {
            string cls = ".umbfy-cd--" + ComponentDesign.Prefixes["Hover"] + "-" + value;
            MatchCollection rules = HoverRule().Matches(css);

            Assert.Contains(
                rules.Cast<Match>(),
                r => r.Groups["selector"].Value.Contains(cls, StringComparison.Ordinal) &&
                     r.Groups["selector"].Value.Contains(":focus-within", StringComparison.Ordinal));
        }
    }

    // ------------------------------------------------------------------ reduced motion

    [Fact]
    public void Every_hover_family_is_neutralised_under_reduced_motion()
    {
        string css = Css();

        // Each family of hover rules carries its own reduced-motion reset next to it; the catch-all in the
        // motion block covers transitions for the rest.
        string[] families =
        [
            ".umbfy-feature-grid__item[class*=\"umbfy-cd--hover-\"]",
            ".umbfy-card[class*=\"umbfy-cd--hover-\"]",
            ":is(.umbfy-stat, .umbfy-testimonial, .umbfy-pricing__plan)[class*=\"umbfy-cd--hover-\"]",
            "[class*=\"umbfy-cd--hover-\"] *",
        ];

        foreach (string family in families)
        {
            int at = css.IndexOf(family, StringComparison.Ordinal);
            Assert.True(at > 0, family + " has no rule");

            // The nearest @media before it is the reduced-motion one.
            int media = css.LastIndexOf("@media", at, StringComparison.Ordinal);
            Assert.Contains(
                "prefers-reduced-motion",
                css[media..at],
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Parallax_stops_for_reduced_motion_and_without_the_runtime()
    {
        string css = Css();
        string block = css[css.IndexOf("/* Parallax depth", StringComparison.Ordinal)..];
        block = block[..block.IndexOf("/* ----------", StringComparison.Ordinal)];

        // Every rule that actually moves something is gated on the runtime's own class.
        foreach (Match rule in MovingRule().Matches(block))
        {
            Assert.Contains("html.umbfy-motion-on", rule.Groups["selector"].Value, StringComparison.Ordinal);
        }

        Assert.Contains("@media (prefers-reduced-motion: reduce)", block, StringComparison.Ordinal);

        // The runtime leaves before it sets anything, so --umbfy-parallax stays at its 0 fallback.
        string js = Js();
        Assert.True(
            js.IndexOf("prefers-reduced-motion", StringComparison.Ordinal) <
            js.IndexOf("setProperty(\"--umbfy-parallax\"", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ no layout shift

    [Fact]
    public void The_motion_layer_only_moves_paint_properties()
    {
        string css = Css();
        string block = css[css.IndexOf("/* Entrance animations.", StringComparison.Ordinal)..];

        foreach (Match rule in MotionOnRule().Matches(block))
        {
            string declarations = rule.Groups["body"].Value;
            foreach (string property in new[] { "width", "height", "top", "left", "margin", "padding", "inset" })
            {
                Assert.DoesNotMatch(@"(^|;|\s)" + property + @"\s*:", declarations);
            }
        }
    }

    // ------------------------------------------------------------------ one source of truth

    [Fact]
    public void Parallax_depth_comes_from_the_stylesheet_not_a_second_copy_in_the_runtime()
    {
        string css = Css();
        string js = Js();

        Assert.Contains("--umbfy-parallax-strength", js, StringComparison.Ordinal);

        // Every strength the stylesheet declares, and no magic number repeated in the runtime.
        foreach (string value in ComponentDesign.Choices["Parallax"])
        {
            string cls = ".umbfy-cd--" + ComponentDesign.Prefixes["Parallax"] + "-" + value;
            Match declared = StrengthRule().Match(css[css.IndexOf(cls + " {", StringComparison.Ordinal)..]);
            Assert.True(declared.Success, cls + " declares no --umbfy-parallax-strength");
            Assert.DoesNotContain(
                "parallax-" + value,
                js,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_runtime_reads_each_strength_once_outside_the_scroll_tick()
    {
        string js = Js();

        // getComputedStyle inside the per-frame loop would read the layout on every scroll frame.
        int collection = js.IndexOf("querySelectorAll(parallaxSel)", StringComparison.Ordinal);
        int tick = js.IndexOf("const tick =", StringComparison.Ordinal);
        Assert.True(collection > 0 && tick > collection);
        Assert.DoesNotContain("getComputedStyle", js[tick..], StringComparison.Ordinal);
    }

    [Fact]
    public void The_runtime_is_still_small_and_still_backs_off()
    {
        string js = Js();

        Assert.True(js.Length < 4096, "motion runtime grew to " + js.Length + " bytes");
        Assert.Contains("IntersectionObserver", js, StringComparison.Ordinal);
        Assert.Contains("focusin", js, StringComparison.Ordinal);
        Assert.Contains("beforeprint", js, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?<selector>[^{}]*:hover[^{}]*)\{(?<body>[^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex HoverRule();

    [GeneratedRegex(@"(?<selector>[^{}]+)\{[^{}]*(transform|background-position)\s*:(?![^;]*none)[^;]*;", RegexOptions.CultureInvariant)]
    private static partial Regex MovingRule();

    [GeneratedRegex(@"(?<selector>html\.umbfy-motion-on[^{}]*)\{(?<body>[^{}]*)\}", RegexOptions.CultureInvariant)]
    private static partial Regex MotionOnRule();

    [GeneratedRegex(@"--umbfy-parallax-strength:\s*(?<value>[0-9.]+)", RegexOptions.CultureInvariant)]
    private static partial Regex StrengthRule();

    private static string Root()
    {
        string? dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir!;
    }
}
