using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.86: Accordion / FAQ (six styles, FAQ structured data) and Tabs (five styles, images, anchors).</summary>
public sealed class Sk086AccordionTabsTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static readonly FaqItem[] Questions =
    [
        new("Can I cancel any time?", "<p>Yes, from your account page.</p>", AnchorId: "cancel"),
        new("Do you offer refunds?", "<p>Within <strong>30 days</strong>.</p>", InitiallyOpen: true, IconKey: "shield"),
    ];

    private static string Faq(string variant, FaqAccordionContent? content = null) =>
        Renderer.RenderFaq(new(
            content ?? new FaqAccordionContent("Questions", Questions, "Answers to common questions."),
            variant,
            "site:default",
            "umbfy-block umbfy-component--faq umbfy-component--variant-" + variant,
            InstanceId: "b0123456789"));

    private static readonly TabItem[] Panels =
    [
        new("Overview", "<p>All in one place.</p>"),
        new("Billing", "<p>Invoices monthly.</p>", PanelId: "billing", IconKey: "card", MediaUrl: "/media/billing.png", MediaAlt: "Invoice screen"),
        new("Security", "<p>SSO and audit log.</p>"),
    ];

    private static string Tabs(string variant, int active = 0) =>
        Renderer.RenderTabs(new(
            new TabsContent("Explore the product", Panels, active, Description: "Everything your team needs."),
            variant,
            "site:default",
            "umbfy-block umbfy-component--tabs umbfy-component--variant-" + variant,
            InstanceId: "b0123456789"));

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    // ------------------------------------------------------------------ Accordion / FAQ

    [Theory]
    [InlineData("single-column")]
    [InlineData("two-column")]
    [InlineData("bordered")]
    [InlineData("minimal")]
    [InlineData("split")]
    [InlineData("numbered")]
    public void EachAccordionStyle_MarksItsList(string variant) =>
        Assert.Contains($"<div class=\"umbfy-faq__list umbfy-faq__list--{variant}\">", Faq(variant), StringComparison.Ordinal);

    [Fact]
    public void AnItem_IsANativeDisclosure_WithTitleAndAPlusMinusToggle()
    {
        string html = Faq("single-column");

        Assert.Contains("<details class=\"umbfy-faq__item\" id=\"cancel\"><summary class=\"umbfy-faq__question\"><span class=\"umbfy-faq__title\">Can I cancel any time?</span><span class=\"umbfy-faq__toggle\" aria-hidden=\"true\"></span></summary>", html, StringComparison.Ordinal);
        Assert.Contains("<details class=\"umbfy-faq__item\" open><summary class=\"umbfy-faq__question\"><span class=\"umbfy-faq__icon\" data-icon=\"shield\" aria-hidden=\"true\"></span>", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-faq__answer\"><p>Within <strong>30 days</strong>.</p></div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-faq__number", html, StringComparison.Ordinal);
        Assert.DoesNotContain("application/ld+json", html, StringComparison.Ordinal);
    }

    [Fact]
    public void OneOpenAtATime_SharesANameAcrossTheItems()
    {
        string html = Faq("single-column", new FaqAccordionContent("Q", Questions, AllowMultipleOpen: false));
        Assert.Equal(2, html.Split("name=\"umbfy-faq-b0123456789\"").Length - 1);
    }

    [Fact]
    public void TwoColumns_SplitsTheItemsIntoFixedHalves()
    {
        FaqItem[] five = [.. Enumerable.Range(1, 5).Select(i => new FaqItem($"Q{i}", "<p>A</p>"))];
        string html = Faq("two-column", new FaqAccordionContent("Q", five));
        string[] columns = html.Split("<div class=\"umbfy-faq__column\">")[1..];
        Assert.Equal(2, columns.Length);
        Assert.Equal(3, columns[0].Split("<details").Length - 1); // the first column takes the extra item
        Assert.Equal(2, columns[1].Split("<details").Length - 1);
    }

    [Fact]
    public void Numbered_LeadsEachQuestionWithItsNumber() =>
        Assert.Contains("<span class=\"umbfy-faq__number\" aria-hidden=\"true\">02</span>", Faq("numbered"), StringComparison.Ordinal);

    [Fact]
    public void SideBySide_PutsTheIntroAndButtonsInAColumnBesideTheItems()
    {
        string html = Faq("split");
        int intro = At(html, "<div class=\"umbfy-faq__intro\">");
        Assert.True(At(html, "<div class=\"umbfy-faq__split\">") < intro);
        Assert.True(intro < At(html, "Questions") && At(html, "Answers to common questions.") < At(html, "umbfy-faq__list"));
    }

    [Fact]
    public void FaqStructuredData_IsOptIn_AndListsEveryAnsweredQuestion()
    {
        string html = Faq("single-column", new FaqAccordionContent("Q", [.. Questions, new("No answer yet", "")], StructuredData: true));
        string json = html.Split("<script type=\"application/ld+json\">")[1].Split("</script>")[0];

        using JsonDocument doc = JsonDocument.Parse(json);
        Assert.Equal("FAQPage", doc.RootElement.GetProperty("@type").GetString());
        JsonElement entities = doc.RootElement.GetProperty("mainEntity");
        Assert.Equal(2, entities.GetArrayLength()); // the question without an answer is left out
        Assert.Equal("Do you offer refunds?", entities[1].GetProperty("name").GetString());
        Assert.Equal("<p>Within <strong>30 days</strong>.</p>", entities[1].GetProperty("acceptedAnswer").GetProperty("text").GetString());
        Assert.DoesNotContain("</p>", json, StringComparison.Ordinal); // "<" is escaped inside the script element
    }

    [Fact]
    public void FaqStructuredData_CannotBreakOutOfItsScript()
    {
        string? json = FaqStructuredData.Json([new FaqItem("</script><script>alert(1)</script>", "<p>x</p>")]);
        Assert.NotNull(json);
        Assert.DoesNotContain("</script>", json, StringComparison.OrdinalIgnoreCase);
        Assert.Null(FaqStructuredData.Json([new FaqItem("Q", " ")]));
    }

    [Theory]
    [InlineData("List", "single-column")]
    [InlineData("Cards", "bordered")]
    [InlineData("Side by Side", "split")]
    [InlineData("Two Columns", "two-column")]
    [InlineData(null, "single-column")]
    [InlineData("retired", "single-column")]
    public void AccordionStyleNames_Resolve(string? stored, string expected) => Assert.Equal(expected, AccordionLayout.Normalize(stored));

    // ------------------------------------------------------------------ Tabs

    [Theory]
    [InlineData("horizontal")]
    [InlineData("vertical")]
    [InlineData("pills")]
    [InlineData("boxed")]
    [InlineData("segmented")]
    public void EachTabsStyle_MarksItsWrapper_AndOnlySideTabsRunVertically(string variant)
    {
        string html = Tabs(variant);
        Assert.Contains($"<div class=\"umbfy-tabs umbfy-tabs--{variant}\" data-umbfy-tabs>", html, StringComparison.Ordinal);
        Assert.Equal(variant == "vertical", html.Contains("aria-orientation=\"vertical\"", StringComparison.Ordinal));
    }

    [Fact]
    public void Tabs_AreLabelled_AndInactivePanelsStayFindable()
    {
        string html = Tabs("horizontal");

        Assert.Contains("<div role=\"tablist\" class=\"umbfy-tabs__list\" aria-label=\"Explore the product\">", html, StringComparison.Ordinal);
        Assert.Contains("<p class=\"umbfy-lead\">Everything your team needs.</p>", html, StringComparison.Ordinal);
        Assert.Contains("aria-selected=\"true\" tabindex=\"0\" data-umbfy-tab><span>Overview</span></button>", html, StringComparison.Ordinal);
        // Find-in-page still reaches the hidden panels; every panel can take focus.
        Assert.Equal(2, html.Split("hidden=\"until-found\"").Length - 1);
        Assert.Equal(3, html.Split("role=\"tabpanel\"").Length - 1);
        Assert.Equal(3, System.Text.RegularExpressions.Regex.Count(html, "aria-labelledby=\"umbfy-b0123456789-tab-\\d\" tabindex=\"0\""));
    }

    [Fact]
    public void ATab_WithAnAnchorImageAndIcon_RendersThemAll()
    {
        string html = Tabs("horizontal", active: 1);

        Assert.Contains("aria-controls=\"billing\" aria-selected=\"true\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-tabs__icon\" data-icon=\"card\" aria-hidden=\"true\"></span><span>Billing</span>", html, StringComparison.Ordinal);
        Assert.Contains("<div role=\"tabpanel\" class=\"umbfy-tabs__panel umbfy-tabs__panel--media\" id=\"billing\"", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-tabs__media\"><img src=\"/media/billing.png\" alt=\"Invoice screen\"", html, StringComparison.Ordinal);
        // The default (generated) ids still apply to tabs without an anchor.
        Assert.Contains("id=\"umbfy-b0123456789-panel-0\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TabsScript_OpensLinkedAndFoundPanels_AndReversesArrowsRightToLeft()
    {
        string script = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-tabs.js"));
        Assert.Contains("\"beforematch\"", script, StringComparison.Ordinal);
        Assert.Contains("\"hashchange\"", script, StringComparison.Ordinal);
        Assert.Contains("panel.setAttribute(\"hidden\", \"until-found\")", script, StringComparison.Ordinal);
        Assert.Contains("rtl ? \"ArrowLeft\" : \"ArrowRight\"", script, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Underline", "horizontal")]
    [InlineData("Side Tabs", "vertical")]
    [InlineData("Enclosed", "boxed")]
    [InlineData("SEGMENTED", "segmented")]
    [InlineData(null, "horizontal")]
    [InlineData("retired", "horizontal")]
    public void TabsStyleNames_Resolve(string? stored, string expected) => Assert.Equal(expected, TabsLayout.Normalize(stored));

    // ------------------------------------------------------------------ registry, schema, stylesheet

    [Fact]
    public void Registries_ListEveryStyle_DefaultsFirst()
    {
        Assert.Equal(AccordionLayout.Variants, FaqAccordionComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("single-column", FaqAccordionComponent.Instance.DefaultVariantId);
        Assert.Equal(TabsLayout.Variants, TabsComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("horizontal", TabsComponent.Instance.DefaultVariantId);
        Assert.All(FaqAccordionComponent.Instance.SupportedVariants.Concat(TabsComponent.Instance.SupportedVariants), v => Assert.True(v.Description.Length > 20, v.Id));
    }

    [Fact]
    public void Schema_LabelsTheNewFields()
    {
        IReadOnlyDictionary<string, (string Name, string Description)> Labels(Guid key) =>
            StarterKitComponentSchemaInstaller.ContentLabels.Single(l => l.ElementKey == key).Labels;

        Assert.Contains("faqStructuredData", Labels(ComponentSchemaAliases.FaqContentKey).Keys);
        Assert.Contains("buttons", Labels(ComponentSchemaAliases.FaqContentKey).Keys);
        Assert.Contains("iconKey", Labels(ComponentSchemaAliases.FaqItemKey).Keys);
        Assert.Contains("description", Labels(ComponentSchemaAliases.TabsContentKey).Keys);
        Assert.Equal(
            new[] { "anchorId", "buttons", "content", "iconKey", "label", "media", "mediaAlt" },
            Labels(ComponentSchemaAliases.TabItemKey).Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Stylesheet_StylesEveryStyle_AndAnimatesOnlyWhereItCan()
    {
        Assert.Contains("@supports (interpolate-size: allow-keywords)", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-faq__item[open] .umbfy-faq__toggle::after { transform: rotate(0deg); }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-faq__list--bordered > .umbfy-faq__item[open]", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-tabs--segmented .umbfy-tabs__list {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-tabs--boxed .umbfy-tabs__panel {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-tabs--vertical { display: grid;", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-component--tabs.umbfy-component--variant-", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-component--faq.umbfy-component--variant-", Css, StringComparison.Ordinal);
    }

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
