using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.89: Logo Cloud — seven styles, logo colour and size, Scrolling Row, real image sizes, linked names.</summary>
public sealed class Sk089LogoCloudTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    private static readonly LogoItem[] Logos =
    [
        new("Northwind", "/media/northwind.svg", "Northwind logo", new UmbfyLinkInput("Northwind", Url: "https://northwind.example/"), Width: 240, Height: 80),
        new("Contoso", "/media/contoso.png"),
        new("Fabrikam", Link: new UmbfyLinkInput("Fabrikam", Url: "https://fabrikam.example/")),
    ];

    private static string Logo(string variant, string colour = "greyscale", string size = "medium", IReadOnlyList<LogoItem>? items = null) =>
        Renderer.RenderLogoCloud(new(
            new LogoCloudContent("Trusted by", items ?? Logos, "Teams of every size.", LogoColour: colour, LogoSize: size),
            variant,
            "site:default",
            "umbfy-block umbfy-component--logo-cloud umbfy-component--variant-" + variant,
            InstanceId: "b0123456789"));

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    [Theory]
    [InlineData("Grid", "static-grid")]
    [InlineData("Row", "inline-row")]
    [InlineData("Faded", "muted")]
    [InlineData("Scrolling Row", "marquee")]
    [InlineData("Tiles", "cards")]
    [InlineData("Side by Side", "split")]
    [InlineData("bordered", "bordered")]
    [InlineData("nope", "static-grid")]
    public void Normalize_AcceptsIdsAndDisplayNames(string input, string expected) =>
        Assert.Equal(expected, LogoCloudLayout.Normalize(input));

    [Theory]
    [InlineData(null, "greyscale")]
    [InlineData("color", "colour")]
    [InlineData("One colour", "mono")]
    [InlineData("rainbow", "greyscale")]
    public void Colour_Normalises(string? input, string expected) => Assert.Equal(expected, LogoCloudLayout.Colour(input));

    [Theory]
    [InlineData("static-grid")]
    [InlineData("bordered")]
    [InlineData("muted")]
    [InlineData("cards")]
    [InlineData("split")]
    public void EachStyle_MarksItsList(string variant) =>
        Assert.Contains($"<ul class=\"umbfy-logo-cloud__list umbfy-logo-cloud__list--{variant}\">", Logo(variant), StringComparison.Ordinal);

    [Fact]
    public void TheScrollingRow_IsATabStopOfItsOwn_SoAKeyboardCanScrollIt()
    {
        // The inline row scrolls sideways on a phone. A scrolling region no keyboard can reach strands its
        // content (WCAG 2.1.1), so the list takes a tab stop and a name that says what it does.
        Assert.Contains(
            "<ul class=\"umbfy-logo-cloud__list umbfy-logo-cloud__list--inline-row\" tabindex=\"0\" aria-label=\"Logos (scroll sideways)\">",
            Logo("inline-row"),
            StringComparison.Ordinal);

        // A style that wraps instead of scrolling takes no tab stop: there would be nothing to scroll.
        Assert.DoesNotContain("tabindex=\"0\"", Logo("static-grid"), StringComparison.Ordinal);
    }

    [Fact]
    public void Images_UseTheMediaSize_OrNone_NeverAFixedBox()
    {
        string html = Logo("static-grid");
        Assert.Contains("<img src=\"/media/northwind.svg\" alt=\"Northwind logo\" width=\"240\" height=\"80\" loading=\"lazy\" decoding=\"async\" />", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"/media/contoso.png\" alt=\"Contoso\" loading=\"lazy\" decoding=\"async\" />", html, StringComparison.Ordinal);
        Assert.DoesNotContain("width=\"160\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ABrandWithoutALogo_KeepsItsLink()
    {
        string html = Logo("static-grid");
        Assert.Contains("<a href=\"https://fabrikam.example/\"", html, StringComparison.Ordinal);
        Assert.Contains("><span class=\"umbfy-logo-cloud__text\">Fabrikam</span></a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ColourAndSize_AddSectionClasses_OnlyWhenNotTheDefault()
    {
        Assert.DoesNotContain("umbfy-logo-cloud--", Logo("static-grid").Split('>')[0], StringComparison.Ordinal);
        string head = Logo("static-grid", "mono", "large").Split('>')[0];
        Assert.Contains("umbfy-logo-cloud--mono umbfy-logo-cloud--large", head, StringComparison.Ordinal);
        Assert.Contains("umbfy-logo-cloud--colour", Logo("static-grid", "colour").Split('>')[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ScrollingRow_RepeatsTheLogosOnce_HiddenAndOutOfTheTabOrder_WithAPauseSwitch()
    {
        string html = Logo("marquee");
        Assert.Contains("<div class=\"umbfy-logo-cloud__marquee\" style=\"--umbfy-marquee-duration:12s\">", html, StringComparison.Ordinal);
        Assert.Contains("<label class=\"umbfy-logo-cloud__pause\"><input type=\"checkbox\" class=\"umbfy-logo-cloud__pause-input\"><span>Pause</span></label>", html, StringComparison.Ordinal);
        Assert.Equal(2, html.Split("<ul class=\"umbfy-logo-cloud__list umbfy-logo-cloud__list--marquee\"").Length - 1);
        string copy = html.Split("aria-hidden=\"true\">")[1];
        Assert.Contains("tabindex=\"-1\"", copy, StringComparison.Ordinal);
        Assert.Contains("alt=\"\"", copy, StringComparison.Ordinal);
        Assert.Equal(1, html.Split("alt=\"Northwind logo\"").Length - 1); // named once, for the visible list
        Assert.Equal(60, LogoCloudLayout.LoopSeconds(20));
        Assert.Equal(90, LogoCloudLayout.LoopSeconds(100));
    }

    [Fact]
    public void SideBySide_PutsTheIntroBesideTheLogos()
    {
        string html = Logo("split");
        int intro = At(html, "<div class=\"umbfy-logo-cloud__intro\">");
        Assert.True(At(html, "<div class=\"umbfy-logo-cloud__split\">") < intro);
        Assert.True(intro < At(html, "Trusted by") && At(html, "Teams of every size.") < At(html, "umbfy-logo-cloud__list"));
    }

    [Fact]
    public void Stylesheet_CoversColourSizeStylesAndReducedMotion()
    {
        Assert.Contains(".umbfy-logo-cloud--mono .umbfy-logo-cloud__item img { filter: brightness(0); opacity: .8; }", Css, StringComparison.Ordinal);
        Assert.Contains(":is(.umbfy-on-dark.umbfy-logo-cloud--mono, .umbfy-on-dark .umbfy-logo-cloud--mono) .umbfy-logo-cloud__item img { filter: brightness(0) invert(1); }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-logo-cloud--large .umbfy-logo-cloud__item img { height: 4rem; max-height: 4rem;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-site .umbfy-logo-cloud__item a, .umbfy-logo-cloud__item a { color: inherit; text-decoration: none; }", Css, StringComparison.Ordinal);
        Assert.Contains("@keyframes umbfy-logo-marquee { to { transform: translateX(-50%); } }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-logo-cloud__marquee:has(.umbfy-logo-cloud__pause-input:checked) .umbfy-logo-cloud__track { animation-play-state: paused; }", Css, StringComparison.Ordinal);
        string reduced = Css.Split("@keyframes umbfy-logo-marquee-rtl")[1];
        Assert.Contains(".umbfy-logo-cloud__track { animation: none; width: auto; }", reduced, StringComparison.Ordinal);
        Assert.Contains(".umbfy-grid--fixed :is(.umbfy-logo-cloud__list--static-grid, .umbfy-logo-cloud__list--bordered, .umbfy-logo-cloud__list--cards)", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_AddsButtonsColourSizeAndGridLayout()
    {
        string design = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Design.cs");
        Assert.Contains("Prop(\"buttons\", \"Buttons\", buttonGroup, \"content\", \"Content\", 2, LogoCloudButtonsHelp)", design, StringComparison.Ordinal);
        Assert.Contains("Prop(\"logoColour\", \"Logo Colour\", logoColour", design, StringComparison.Ordinal);
        Assert.Contains("Prop(\"logoSize\", \"Logo Size\", logoSize", design, StringComparison.Ordinal);
        Assert.Contains("visual: \"logo-colour\"", design, StringComparison.Ordinal);
        string gridKeys = design.Split("private static readonly Guid[] GridSettingsKeys =")[1].Split(';')[0];
        Assert.Contains("ComponentSchemaAliases.LogoCloudSettingsKey", gridKeys, StringComparison.Ordinal);
        Assert.Equal(LogoCloudLayout.Variants, LogoCloudComponent.Instance.SupportedVariants.Select(v => v.Id));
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
