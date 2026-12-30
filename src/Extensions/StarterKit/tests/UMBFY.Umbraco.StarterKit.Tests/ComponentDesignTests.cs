using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.6: per-component styling, entrance animations, hover effects and the motion runtime.</summary>
public sealed partial class ComponentDesignTests
{
    private static (BlockAppearanceMapper Mapper, DefaultHttpContext Http) Mapper()
    {
        DefaultHttpContext http = new();
        return (new BlockAppearanceMapper(new FakeMediaResolver(), new ComponentVariantResolver(), new HttpContextAccessor { HttpContext = http }), http);
    }

    [Fact]
    public void StoredDesigns_AreValidated_AndTimingNeedsAnAnimation()
    {
        ComponentDesign d = ComponentDesign.Parse("""{"preset":"card","animation":"slide-up","duration":"slow","trigger":"load","hover":"wobble","css":"x"}""");
        Assert.Equal(new ComponentDesign { Preset = "card", Animation = "slide-up", Duration = "slow", Trigger = "load" }, d);
        Assert.True(d.HasPanel);
        Assert.True(d.Animates);

        // Timing without an animation is dropped; "none" is not an animation.
        Assert.Equal(new ComponentDesign { Hover = "lift" }, ComponentDesign.Parse("""{"hover":"lift","duration":"slow","delay":"long"}"""));
        Assert.False(ComponentDesign.Parse("""{"animation":"none","duration":"fast"}""").Animates);
        Assert.Null(ComponentDesign.Parse("""{"animation":"none","duration":"fast"}""").Duration);
        Assert.True(ComponentDesign.Parse("""{"parallax":"medium"}""").HasParallax);
        Assert.True(ComponentDesign.Parse("""{"parallax":"strong"}""").NeedsMotion);
        Assert.False(ComponentDesign.Parse("""{"parallax":"wobble"}""").HasParallax);
        Assert.True(ComponentDesign.Parse("not json").IsEmpty);
        Assert.False(ComponentDesign.Parse("""{"border":"none","radius":"none"}""").HasPanel);
    }

    [Fact]
    public void Classes_CoverEveryChoice_AndMarkPanels()
    {
        ComponentDesign d = new() { Border = "accent", Radius = "large", Margin = "small", ColumnGap = "loose", Animation = "stagger", Delay = "short", Hover = "shadow" };
        Assert.Equal(
            ["umbfy-cd--panel", "umbfy-cd--border-accent", "umbfy-cd--radius-large", "umbfy-cd--margin-small", "umbfy-cd--gap-loose", "umbfy-cd--anim-stagger", "umbfy-cd--delay-short", "umbfy-cd--hover-shadow"],
            d.CssClasses());
        Assert.Empty(new ComponentDesign().CssClasses());
    }

    [Fact]
    public void Mapper_WithoutADesign_IsUnchanged_AndDoesNotLoadTheRuntime()
    {
        (BlockAppearanceMapper mapper, DefaultHttpContext http) = Mapper();
        IPublishedElement plain = Fake.Element(ComponentSchemaAliases.HeroSettings, ("variant", "split"));
        IPublishedElement empty = Fake.Element(ComponentSchemaAliases.HeroSettings, ("variant", "split"), (SiteBuilderAliases.ComponentDesign, "{}"));
        Assert.Equal(mapper.Map(HeroComponent.Instance, plain).Classes, mapper.Map(HeroComponent.Instance, empty).Classes);
        Assert.False(UmbfyMotion.IsRequired(http));

        // Styling alone never loads the runtime either.
        mapper.Map(HeroComponent.Instance, Fake.Element(ComponentSchemaAliases.HeroSettings, (SiteBuilderAliases.ComponentDesign, """{"preset":"card","hover":"lift"}""")));
        Assert.False(UmbfyMotion.IsRequired(http));
    }

    [Fact]
    public void Mapper_AddsDesignClasses_AndAnAnimatedBlockRequiresTheRuntime()
    {
        (BlockAppearanceMapper mapper, DefaultHttpContext http) = Mapper();
        BlockAppearance look = mapper.Map(FeatureGridComponent.Instance, Fake.Element(ComponentSchemaAliases.FeatureGridSettings,
            (SiteBuilderAliases.ComponentDesign, """{"preset":"tinted","animation":"fade","easing":"snappy"}""")));
        Assert.Contains("umbfy-cd--panel", look.Classes);
        Assert.Contains("umbfy-cd--anim-fade", look.Classes);
        Assert.Contains("umbfy-cd--ease-snappy", look.Classes);
        Assert.True(UmbfyMotion.IsRequired(http));
        Assert.Equal("<script src=\"/App_Plugins/UMBFY.StarterKit/umbfy-motion.js?v=" + StarterKitAssets.Version + "\"></script>", UmbfyMotion.ScriptTag());

        // A hidden block doesn't pull the runtime onto the page.
        (BlockAppearanceMapper mapper2, DefaultHttpContext http2) = Mapper();
        mapper2.Map(FeatureGridComponent.Instance, Fake.Element(ComponentSchemaAliases.FeatureGridSettings,
            (SiteBuilderAliases.HideBlock, true), (SiteBuilderAliases.ComponentDesign, """{"animation":"fade"}""")));
        Assert.False(UmbfyMotion.IsRequired(http2));
    }

    [Fact]
    public void Schema_AddsDesignAndMotion_ToSectionsAndMarketingComponentsOnly()
    {
        Assert.StartsWith("starter-kit-site-builder-v", SiteBuilderAliases.SchemaVersion);
        IReadOnlyList<Guid> keys = StarterKitComponentSchemaInstaller.ComponentDesignSettingsKeys;
        Assert.Contains(SiteBuilderAliases.SectionBlockSettingsKey, keys);
        Assert.Contains(ComponentSchemaAliases.PricingSettingsKey, keys);
        Assert.Contains(SiteBuilderAliases.NewsletterSettingsKey, keys);
        Assert.DoesNotContain(SiteBuilderAliases.ImageBlockSettingsKey, keys);
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Contains(ComponentSchemaAliases.InstagramFeedSettingsKey, keys);
        Assert.Contains(ComponentSchemaAliases.HtmlEmbedSettingsKey, keys);
        Assert.Contains(ComponentSchemaAliases.SiteMapSettingsKey, keys);
        Assert.Equal(33, keys.Count); // 0.96: + Map & Location; 0.97: + Safe Embed, Code Block; 0.100: + Instagram Feed; 0.101: + HTML Embed; 0.102: + Site Map
        Assert.Equal("Umbfy.StarterKit.PropertyEditorUi.ComponentDesigner", PropertyEditorCatalog.ComponentDesigner);
    }

    [Fact]
    public void Stylesheet_ImplementsEveryClass_AndNeverHidesContentWithoutTheRuntime()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach ((string option, string[] values) in ComponentDesign.Choices)
        {
            foreach (string value in values)
            {
                string cls = "umbfy-cd--" + ComponentDesign.Prefixes[option] + "-" + value;
                Assert.True(css.Contains("." + cls, StringComparison.Ordinal), cls + " has no CSS rule");
            }
        }

        string block = css[css.IndexOf("component design & motion (SK-08.4.6)", StringComparison.Ordinal)..];
        // The "before" state (opacity 0) only exists under html.umbfy-motion-on, which only the runtime sets.
        foreach (Match rule in HiddenRule().Matches(block))
        {
            Assert.Contains("html.umbfy-motion-on", rule.Groups["selector"].Value, StringComparison.Ordinal);
        }

        Assert.Contains("@media (prefers-reduced-motion: reduce)", block, StringComparison.Ordinal);
        Assert.Contains("@media print", block, StringComparison.Ordinal);
        // Entrances only animate opacity and transform.
        foreach (Match t in Regex.Matches(block, @"html\.umbfy-motion-on[^{]*\{\s*transition:(?<v>[^;]*);"))
        {
            Assert.DoesNotMatch(@"\b(width|height|top|left|margin|padding)\b", t.Groups["v"].Value);
        }
    }

    [Fact]
    public void GridLayout_OnAPhone_ShowsOneColumnUnlessThePhoneHasItsOwn()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        string grid = css[css.IndexOf("/* Grid Layout (SK-08.12)", StringComparison.Ordinal)..];
        grid = grid[..grid.IndexOf("@media (min-width: 40rem)", StringComparison.Ordinal)];

        // Setting only the desktop columns, gap or alignment put the desktop column count on a 390px screen,
        // wider than the screen. The phone's columns no longer fall back to the larger devices.
        Assert.Contains("grid-template-columns: repeat(var(--umbfy-grid-cols-sm, 1), minmax(0, 1fr));", grid, StringComparison.Ordinal);
        // Gap and alignment still follow the larger device.
        Assert.Contains("gap: var(--umbfy-grid-gap-sm, var(--umbfy-grid-gap-md, var(--umbfy-grid-gap,", grid, StringComparison.Ordinal);
    }

    [Fact]
    public void Runtime_IsSmall_AndBacksOffForReducedMotion()
    {
        string js = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public", UmbfyMotion.ScriptFile));
        Assert.True(js.Length < 4096, "motion runtime grew to " + js.Length + " bytes");
        Assert.Contains("prefers-reduced-motion: reduce", js, StringComparison.Ordinal);
        Assert.Contains("IntersectionObserver", js, StringComparison.Ordinal);
        Assert.Contains("focusin", js, StringComparison.Ordinal);
        Assert.Contains("beforeprint", js, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"(?<selector>[^{}]+)\{\s*opacity:\s*0;", RegexOptions.CultureInvariant)]
    private static partial Regex HiddenRule();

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
