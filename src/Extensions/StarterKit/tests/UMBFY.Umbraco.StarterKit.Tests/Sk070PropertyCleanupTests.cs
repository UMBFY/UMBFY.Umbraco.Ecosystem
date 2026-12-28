using System.Reflection;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.70: every field an editor sees changes the page (found by the QA component lab).</summary>
public sealed class Sk070PropertyCleanupTests
{
    private static readonly UmbfyLinkResolver Links = new();
    private static readonly MarketingMarkupRenderer Marketing = new(new FoundationMarkupRenderer(), Links);

    private static UmbfyButtonGroup Buttons(string label) =>
        new ButtonGroupResolver(Links, new PropertyEditorValueValidator()).Resolve(
            [new UmbfyButtonInput(new UmbfyLinkInput(label, Url: "/compare/"), ButtonStyleValue.Primary())]);

    private static ContactFormRenderModel Contact(HeadingValue? heading, UmbfyTextStyle? lead = null) => new(
        "Say hello", "We reply fast.", ShowPhone: false, ShowCompany: false, ShowSubject: false,
        null, null, null, "Send", "Thanks!", ContactFormFields.Endpoint,
        Guid.NewGuid(), Guid.NewGuid(), "__RequestVerificationToken", "csrf", "timing", "stacked",
        "umbfy-block", null, "contact", "b1", ShowSuccess: false, ShowError: false, IsPreview: false, DeliveryConfigured: true,
        HeadingChrome: heading, LeadStyle: lead);

    [Fact]
    public void FormHeading_PlainText_KeepsItsMarkup()
    {
        string html = new SiteBuilderMarkupRenderer().RenderContactForm(Contact(new HeadingValue("Say hello")));
        Assert.Contains("<h2 class=\"umbfy-contact-form__heading\">Say hello</h2>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-contact-form__description\">We reply fast.</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FormHeading_UsesTheHeadingEditor_ElementEyebrowAndLine()
    {
        string h3 = new SiteBuilderMarkupRenderer().RenderContactForm(Contact(new HeadingValue("Say hello", Element: "h3")));
        Assert.Contains("<h3 class=\"umbfy-contact-form__heading\">", h3, StringComparison.Ordinal);

        string chrome = new SiteBuilderMarkupRenderer().RenderContactForm(
            Contact(new HeadingValue("Say hello", Eyebrow: "Contact", Line: "bottom", Weight: "l")));
        Assert.Contains("umbfy-heading--line-bottom", chrome, StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--weight-l", chrome, StringComparison.Ordinal);
        Assert.Contains(">Contact</p>", chrome, StringComparison.Ordinal);
    }

    [Fact]
    public void FormIntro_UsesIntroTextStyle()
    {
        string html = new SiteBuilderMarkupRenderer().RenderContactForm(
            Contact(new HeadingValue("Say hello"), new UmbfyTextStyle("p", "umbfy-type-body-large")));
        Assert.Contains("<p class=\"umbfy-contact-form__description umbfy-type-body-large\">", html, StringComparison.Ordinal);
    }

    [Fact]
    public void IconList_AppliesItemSettings_AndKeepsPlainItemsUnchanged()
    {
        IconListContent content = new("Benefits",
        [
            new FeatureItem("Plain"),
            new FeatureItem("Styled", "Text", Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--brand", "--x:1", new UmbfyTextStyle("h4"), new UmbfyTextStyle("p", "umbfy-type-body-small"))),
        ]);
        string html = Marketing.RenderIconList(new MarketingRenderModel<IconListContent>(content, "vertical", "t", "umbfy-block"));

        // 0.93: every item has the item / body classes (the Icon List styles target them).
        Assert.Contains("<li class=\"umbfy-icon-list__item\"><div class=\"umbfy-icon-list__body\"><strong class=\"umbfy-icon-list__title\">Plain</strong>", html, StringComparison.Ordinal);
        Assert.Contains("<li class=\"umbfy-icon-list__item umbfy-scheme umbfy-scheme--brand\" style=\"--x:1\">", html, StringComparison.Ordinal);
        Assert.Contains("<h4 class=\"umbfy-icon-list__title\">Styled</h4>", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-type-body-small\">Text</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Pricing_RendersTheSectionButtons()
    {
        PricingTableContent content = new("Plans", [new PricingPlan("Team", 29m)], Buttons: Buttons("Compare all plans"));
        string html = Marketing.RenderPricing(new MarketingRenderModel<PricingTableContent>(content, "three-plans", "t", "umbfy-block"));
        Assert.Contains("Compare all plans", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_NoIntroTextStyleWhereThereIsNoIntro_AndItIsRetiredOnUpgrade()
    {
        // 0.93: Tabs has a Description (since 0.86), so its Intro Text Style is installed again too.
        Assert.DoesNotContain(new RetiredProperty(ComponentSchemaAliases.TabsSettingsKey, SiteBuilderAliases.TextStyle), RetiredSchema.Properties);
        // 0.92: Video has a Description again, so its Intro Text Style is installed, not retired.
        Assert.DoesNotContain(new RetiredProperty(ComponentSchemaAliases.VideoEmbedSettingsKey, SiteBuilderAliases.TextStyle), RetiredSchema.Properties);
    }

    [Fact]
    public void SchemaStamp_ChangesWithThePackageVersion_SoEveryReleaseUpgrades()
    {
        string version = typeof(Composers.StarterKitSchemaStartupHandler).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        Assert.Contains("|" + version, Composers.StarterKitSchemaStartupHandler.CurrentStamp(new StarterKitOptions()), StringComparison.Ordinal);
    }
}
