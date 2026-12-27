using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.76: cards — pictures for every card choice, per-item design, card structure and layouts.</summary>
public sealed class Sk076CardsTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
    private const string Image = "/media/a/photo.jpg";

    private static BlockMappingServices Services()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        FakeMediaResolver media = new();
        UmbfyLinkResolver links = new();
        return new BlockMappingServices(registry, new BlockAppearanceMapper(media, new ComponentVariantResolver()),
            new ButtonGroupResolver(links, new PropertyEditorValueValidator()), links, media);
    }

    private static string Render(params CardItem[] cards) =>
        new MarketingMarkupRenderer(new FoundationMarkupRenderer(), new UmbfyLinkResolver())
            .RenderCardGrid(new MarketingRenderModel<CardGridContent>(new CardGridContent("Cards", cards), "standard", string.Empty, "umbfy-component"));

    [Fact]
    public void CardType_IsCarriedToTheRenderer_StandardMeansNone()
    {
        Assert.Equal("icon", Services().CardAppearance(Fake.Element("s", ("cardType", "icon")), 3)!.Type);
        Assert.Null(Services().CardAppearance(Fake.Element("s", ("cardType", "standard"), ("columnSpan", "2")), 3)!.Type);
    }

    [Fact]
    public void Card_ImageFirst_ThenTheBody()
    {
        string html = Render(new CardItem("Title", "Text", ImageUrl: Image, IconKey: "star", Badge: "New"));

        int image = html.IndexOf("umbfy-card__media", StringComparison.Ordinal);
        int body = html.IndexOf("umbfy-card__body", StringComparison.Ordinal);
        int icon = html.IndexOf("umbfy-card__icon", StringComparison.Ordinal);
        Assert.True(image > 0 && image < body && body < icon, html);
        Assert.Contains("<article class=\"umbfy-card\"><div class=\"umbfy-card__inner\"><img class=\"umbfy-card__media\"", html, StringComparison.Ordinal);
        Assert.EndsWith("</div></div></article></div></div></section>", html.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public void IconCard_ShowsItsIconInsteadOfTheImage_ImageCardTheOtherWayRound()
    {
        string icon = Render(new CardItem("Title", "Text", ImageUrl: Image, IconKey: "star", Appearance: new CardAppearance("umbfy-card--type-icon", Type: "icon")));
        Assert.DoesNotContain("umbfy-card__media", icon, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-card__mark\"><span class=\"umbfy-card__icon\" data-icon=\"star\"", icon, StringComparison.Ordinal);

        // An Icon card without an icon keeps its image rather than showing nothing.
        Assert.Contains("umbfy-card__media", Render(new CardItem("Title", "Text", ImageUrl: Image, Appearance: new CardAppearance("umbfy-card--type-icon", Type: "icon"))), StringComparison.Ordinal);

        string image = Render(new CardItem("Title", "Text", ImageUrl: Image, IconKey: "star", Appearance: new CardAppearance("umbfy-card--type-image", Type: "image")));
        Assert.Contains("umbfy-card__media", image, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-card__icon", image, StringComparison.Ordinal);
    }

    [Fact]
    public void ItemSettings_GetTheItemDesign_AndClearTabs()
    {
        Assert.Equal(5, StarterKitComponentSchemaInstaller.ItemSettingsKeys.Length);
        // 0.104: the same two tab names the block itself uses, so a card does not speak a second vocabulary.
        Assert.Equal(["Design", "Layout", "Responsive"], StarterKitComponentSchemaInstaller.CardSettingsTabs.Select(t => t.Name));
        Assert.Equal(["Design", "Layout", "Responsive"], StarterKitComponentSchemaInstaller.ItemSettingsTabs.Select(t => t.Name));
        Assert.Equal(["design", "layout", "responsive"], StarterKitComponentSchemaInstaller.ItemSettingsTabs.Select(t => t.Alias));

        // 0.105: every item can be hidden per device, like the grid around it.
        Assert.All(
            new[] { StarterKitComponentSchemaInstaller.CardSettingsTabs, StarterKitComponentSchemaInstaller.ItemSettingsTabs },
            tabs => Assert.Equal(["responsive"], tabs.Single(x => x.Alias == "responsive").Properties));

        // Every Card Settings property has a tab, once.
        string[] placed = StarterKitComponentSchemaInstaller.CardSettingsTabs.SelectMany(t => t.Properties).ToArray();
        Assert.Equal(placed.Length, placed.Distinct().Count());
        Assert.Equal(
            ["background", "cardType", "columnSpan", SiteBuilderAliases.ComponentDesign, "imagePosition", "imageRatio", "responsive", "rowSpan", SiteBuilderAliases.TextStyle, SiteBuilderAliases.TitleStyle],
            placed.Order(StringComparer.Ordinal));

        IReadOnlyDictionary<string, (string Name, string Description)> card = StarterKitComponentSchemaInstaller.ItemSettingsLabels
            .Single(l => l.ElementKey == SiteBuilderAliases.CardItemSettingsKey).Labels;
        Assert.Equal("Card style", card[SiteBuilderAliases.ComponentDesign].Name);
        Assert.Contains("corners (shape)", card[SiteBuilderAliases.ComponentDesign].Description, StringComparison.Ordinal);
        Assert.Contains("28rem", card["imagePosition"].Description, StringComparison.Ordinal);
    }

    [Fact]
    public void ItemLists_ShowWhichItemIsWhich()
    {
        Assert.Contains((StarterKitDataTypeCatalog.CardItemsKey, "Card: {=title}"), StarterKitComponentSchemaInstaller.ItemListLabels);
        Assert.Contains((StarterKitDataTypeCatalog.FeatureItemsKey, "Feature: {=title}"), StarterKitComponentSchemaInstaller.ItemListLabels);
        Assert.Contains((StarterKitDataTypeCatalog.PricingPlansKey, "Plan: {=name}"), StarterKitComponentSchemaInstaller.ItemListLabels);
    }

    [Fact]
    public void Pickers_AreRegistered()
    {
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.VisualChoice);
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.ColumnsPicker);
        Assert.NotEqual(SiteBuilderAliases.ComponentDesignDataTypeKey, SiteBuilderAliases.ItemDesignDataTypeKey);
    }

    [Fact]
    public void Stylesheet_CardsAdaptToTheirOwnWidth_AndEveryItemTypeTakesItsDesign()
    {
        Assert.Contains("container: umbfy-card / inline-size;", Css, StringComparison.Ordinal);
        Assert.Contains("@container umbfy-card (min-width: 28rem)", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-card-grid__items:has(> .umbfy-card--span, > .umbfy-card--row-span) { grid-auto-flow: row dense; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-card > .umbfy-badge", Css, StringComparison.Ordinal);
        // Features, statistics, testimonials and plans draw a panel, shadow and corners of their own.
        Assert.Contains(".umbfy-feature-grid__item:is([class*=\"umbfy-cd--shadow-\"], .umbfy-cd--preset-card, .umbfy-cd--preset-elevated) { box-shadow: var(--umbfy-cd-shadow, none); }", Css, StringComparison.Ordinal);
        Assert.Contains(":is(.umbfy-stat, .umbfy-testimonial, .umbfy-pricing__plan)[class*=\"umbfy-cd--preset-\"]:not(.umbfy-scheme)", Css, StringComparison.Ordinal);
        // A styled quote is one card, not a card in a card.
        Assert.Contains("[class*=\"umbfy-cd--shadow-\"]) > .umbfy-testimonial__figure {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-card--media-background:not(.umbfy-scheme) .umbfy-badge,", Css, StringComparison.Ordinal);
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
