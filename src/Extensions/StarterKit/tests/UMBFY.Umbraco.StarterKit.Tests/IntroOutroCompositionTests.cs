using System.Text;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #435: the shared Intro and Outro compositions. The intro keeps a single owner — the Heading
/// composition — and gains only its own switch; the outro is a new closing block that renders nothing unless an
/// editor turned it on and filled something in.
/// </summary>
public sealed class IntroOutroCompositionTests
{
    private static HeadingValue Heading(string text = "", string element = "h2", string? eyebrow = null, string align = "start") =>
        new(text, element, eyebrow, EyebrowAlign: align);

    private static UmbfyButton Button() =>
        new(
            new UmbfyLink(UmbfyLinkKind.External, "Contact us", "/contact"),
            StyleVariant: "primary",
            ColorTokenId: null,
            Size: "m",
            Shape: "rounded",
            Icon: null,
            IconPosition: "start",
            Tracking: ComponentTrackingMetadata.Disabled,
            CssModifier: string.Empty);

    private static string Render(OutroValue? outro, string? sectionAlign = null)
    {
        StringBuilder sb = new();
        if (OutroMarkup.TryOpen(sb, outro, null, null, sectionAlign))
        {
            sb.Append(OutroMarkup.CloseTag);
        }

        return sb.ToString();
    }

    // ---------------------------------------------------------------- aliases and keys

    [Fact]
    public void TheIntroAndOutroAliases_AreDistinct_AndStable()
    {
        Assert.Equal("showIntro", ComponentSchemaAliases.ShowIntroAlias);
        Assert.Equal("showOutro", ComponentSchemaAliases.ShowOutroAlias);
        Assert.Equal("outroHeading", ComponentSchemaAliases.OutroHeadingAlias);
        Assert.Equal("outroDescription", ComponentSchemaAliases.OutroDescriptionAlias);
        Assert.Equal("outroButtons", ComponentSchemaAliases.OutroButtonsAlias);

        string[] all =
        [
            ComponentSchemaAliases.ShowIntroAlias,
            ComponentSchemaAliases.ShowOutroAlias,
            ComponentSchemaAliases.OutroHeadingAlias,
            ComponentSchemaAliases.OutroDescriptionAlias,
            ComponentSchemaAliases.OutroButtonsAlias,
            // The intro's own content stays where it already lives, so these must never collide with it.
            "heading",
            "description",
            "buttons",
        ];
        Assert.Equal(all.Length, all.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheCompositionKeys_AreFixed_AndDoNotCollide()
    {
        Assert.Equal(Guid.Parse("a1000001-0007-4000-8000-000000000050"), ComponentSchemaAliases.BlockOutroCompositionKey);
        Assert.Equal(Guid.Parse("a1000001-0007-4000-8000-000000000051"), ComponentSchemaAliases.BlockIntroCompositionKey);
        Assert.Equal("umbfyBlockOutro", ComponentSchemaAliases.BlockOutroComposition);
        Assert.Equal("umbfyBlockIntro", ComponentSchemaAliases.BlockIntroComposition);

        Guid[] compositions =
        [
            ComponentSchemaAliases.BlockHeadingCompositionKey,
            ComponentSchemaAliases.BlockActionsCompositionKey,
            ComponentSchemaAliases.BlockChromeCompositionKey,
            ComponentSchemaAliases.BlockIntroCompositionKey,
            ComponentSchemaAliases.BlockOutroCompositionKey,
        ];
        Assert.Equal(compositions.Length, compositions.Distinct().Count());
    }

    [Fact]
    public void TheCompositionsAttach_ByCapability_NotToEveryBlock()
    {
        Guid[] targets = StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets;
        Assert.Equal(targets.Length, targets.Distinct().Count());

        // Sections with a body worth closing.
        Assert.Contains(ComponentSchemaAliases.CardGridContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.FeatureGridContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.FaqContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.PricingContentKey, targets);

        // #436: every section that carries the shared Block Heading — its own markup renderer or the marketing
        // one — now honours the switch and the outro, so a map, an embed, a countdown and a code block close the
        // same way a card grid does.
        Assert.Contains(ComponentSchemaAliases.TextSectionContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.MapContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.CodeContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.ScheduleContentKey, targets);
        Assert.Contains(ComponentSchemaAliases.InstagramFeedContentKey, targets);

        // A hero opens a page and its heading is the block's own content, so hiding it would blank the block; a
        // banner is itself the closing block. They are the only two exceptions, and a block with no section
        // header of its own never appears here.
        Assert.DoesNotContain(ComponentSchemaAliases.HeroContentKey, targets);
        Assert.DoesNotContain(ComponentSchemaAliases.CtaBannerContentKey, targets);
    }

    [Fact]
    public void TheTargets_FollowTheHeadingTargets_SoANewSectionNeedsNoSecondList()
    {
        Guid[] expected =
        [
            .. StarterKitComponentSchemaInstaller.HeadingCompositionTargets.Where(key =>
                key != ComponentSchemaAliases.HeroContentKey && key != ComponentSchemaAliases.CtaBannerContentKey),
        ];

        Assert.Equal(expected, StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets);
        Assert.Equal(
            StarterKitComponentSchemaInstaller.HeadingCompositionTargets.Length - 2,
            StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets.Length);
    }

    // ---------------------------------------------------------------- shared advanced settings

    [Fact]
    public void EveryComponentBlock_SharesTheSameAdvancedSettings()
    {
        string[] aliases = [.. StarterKitComponentSchemaInstaller.SharedBlockSettings.Select(s => s.Alias)];

        Assert.Equal(["alignment", "anchorId", "hideBlock", "cssClass"], aliases);
        Assert.Equal(aliases.Length, aliases.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TheEditorsOwnClassNames_AreAShared_AdvancedSetting()
    {
        StarterKitComponentSchemaInstaller.SharedBlockSetting cssClass = Assert.Single(
            StarterKitComponentSchemaInstaller.SharedBlockSettings,
            s => s.Alias == SiteBuilderAliases.CssClass);

        Assert.Equal("advanced", cssClass.Group);
        Assert.Equal("Advanced", cssClass.GroupName);

        // Sits after Anchor Id and Hide This Block, so the Advanced tab reads in the same order on every block.
        Assert.True(StarterKitComponentSchemaInstaller.SharedBlockSettings
            .Where(s => s.Group == "advanced" && s.Alias != SiteBuilderAliases.CssClass)
            .All(s => s.Sort < cssClass.Sort));
    }

    [Fact]
    public void TheClassNamesAnEditorTypes_StayWithinWhatTheRendererAccepts()
    {
        // The field is new; the sanitiser is not. Three at most, lower-cased, never one of the package's own.
        Assert.Equal(
            ["team-intro", "wide-gap", "no-rule"],
            BlockAppearanceMapper.SafeCssClasses("Team-Intro wide-gap umbfy-section no-rule dropped-fourth"));
    }

    [Fact]
    public void TheSchemaStamp_MovedWithTheCompositions() =>
        Assert.Equal("starter-kit-site-builder-v58", UMBFY.Umbraco.StarterKit.SiteBuilder.SiteBuilderAliases.SchemaVersion);

    // ---------------------------------------------------------------- the intro switch

    [Fact]
    public void AnElementWithoutTheIntroSwitch_StillShowsItsIntro() =>
        Assert.True(BlockMappingServices.ShowIntro(null));

    [Fact]
    public void TheRenderModel_ShowsItsIntroByDefault()
    {
        MarketingRenderModel<string> model = new("body", "standard", "theme", "umbfy-section");
        Assert.True(model.ShowIntro);
        Assert.Null(model.Outro);
    }

    // ---------------------------------------------------------------- the outro

    [Fact]
    public void ABlockWithoutTheOutroComposition_RendersNothing() =>
        Assert.Equal(string.Empty, Render(null));

    [Fact]
    public void AnOutroThatIsOff_RendersNothing_AndKeepsWhatItHolds()
    {
        OutroValue outro = new(Show: false, Heading("Ready to start?"), "<p>Talk to us.</p>");
        Assert.Equal(string.Empty, Render(outro));

        // Hidden, not cleared: the values are still on the model for the editor to switch back on.
        Assert.Equal("Ready to start?", outro.Heading.Text);
        Assert.Equal("<p>Talk to us.</p>", outro.DescriptionHtml);
    }

    [Fact]
    public void AnOutroThatIsOnButEmpty_RendersNoWrapperAndNoSpacing()
    {
        Assert.Equal(string.Empty, Render(new OutroValue(Show: true, Heading())));
        Assert.Equal(string.Empty, Render(new OutroValue(Show: true, Heading(), "   ")));
        Assert.Equal(string.Empty, Render(new OutroValue(Show: true, Heading(), null, new UmbfyButtonGroup([]))));
    }

    [Fact]
    public void AnOutroWithOnlyButtons_OpensTheWrapperWithoutAHeading()
    {
        // The caller appends the buttons, so TryOpen writes the wrapper alone.
        string html = Render(new OutroValue(
            Show: true,
            Heading(),
            null,
            new UmbfyButtonGroup([Button()])));

        Assert.Equal("<footer class=\"umbfy-section-outro\"></footer>", html);
    }

    [Fact]
    public void TheOutroHeading_KeepsItsOwnTag_AndItsOwnClass()
    {
        string html = Render(new OutroValue(Show: true, Heading("Still deciding?", "h3")));

        Assert.Contains("<h3 class=\"umbfy-section-outro__heading\">Still deciding?</h3>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-section-header", html, StringComparison.Ordinal);
        Assert.StartsWith("<footer class=\"umbfy-section-outro\">", html, StringComparison.Ordinal);
        Assert.EndsWith("</footer>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOutroHeading_IsEncoded()
    {
        string html = Render(new OutroValue(Show: true, Heading("Tom & Jerry <script>", "h3")));

        Assert.Contains("Tom &amp; Jerry &lt;script&gt;", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOutroEyebrow_RendersWithTheSharedHeadingChrome()
    {
        string html = Render(new OutroValue(Show: true, Heading("Next steps", "h3", "What now")));

        Assert.Contains("umbfy-eyebrow", html, StringComparison.Ordinal);
        Assert.Contains("What now", html, StringComparison.Ordinal);
        // One heading renderer: the chrome wrapper is the same one the intro uses.
        Assert.Contains("umbfy-heading", html, StringComparison.Ordinal);
        Assert.True(html.IndexOf("What now", StringComparison.Ordinal) < html.IndexOf("Next steps", StringComparison.Ordinal));
    }

    [Fact]
    public void TheOutroText_IsWrittenAsMarkup_NotEscapedAgain()
    {
        string html = Render(new OutroValue(Show: true, Heading(), "<p>Read the <strong>guide</strong>.</p>"));

        Assert.Contains("<p>Read the <strong>guide</strong>.</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("&lt;strong&gt;", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOutroWithTextButNoHeading_RendersTheTextAlone()
    {
        string html = Render(new OutroValue(Show: true, Heading(), "<p>Prices exclude VAT.</p>"));

        Assert.Contains("<p>Prices exclude VAT.</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-section-outro__heading", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("umbfy-section umbfy-text-center", "center")]
    [InlineData("umbfy-section umbfy-text-end", "end")]
    public void TheOutro_FollowsTheSectionsAlignment(string cssClasses, string expected)
    {
        string? align = HeadingMarkup.SectionAlign(cssClasses);
        Assert.Equal(expected, align);

        string html = Render(new OutroValue(Show: true, Heading("Next steps", "h3", "What now")), align);
        Assert.Contains("umbfy-heading__eyebrow--" + expected, html, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOutroHeadingWithItsOwnAlignment_WinsOverTheSection()
    {
        string html = Render(
            new OutroValue(Show: true, Heading("Next steps", "h3", "What now") with { Align = "start" }),
            "center");

        Assert.Contains("umbfy-heading__eyebrow--start", html, StringComparison.Ordinal);
    }
}
