using System.Globalization;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.85: Pricing — six styles, readable prices, a monthly / yearly switch and a real comparison table.</summary>
public sealed class Sk085PricingTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly PricingPlan Free = new("Starter", 0, "EUR", DisplayPriceText: "Free",
        Features: [new("Up to 3 users"), new("Storage: 1 GB"), new("SSO", Included: false)]);

    private static readonly PricingPlan Growth = new("Growth", 29, "EUR", BillingPeriod: "per user / month", Highlighted: true, Badge: "Most popular",
        Features: [new("Up to 3 users"), new("Storage: 50 GB"), new("Reporting")], YearlyPrice: 23);

    private static readonly PricingPlan Custom = new("Enterprise", null, DisplayPriceText: "Custom",
        Features: [new("SSO"), new("storage: Unlimited")]);

    private static string Render(string variant, IReadOnlyList<PricingPlan>? plans = null, PricingBilling? billing = null)
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = English;
        try
        {
            return Renderer.RenderPricing(new(
                new PricingTableContent("Plans", plans ?? [Free, Growth, Custom], Billing: billing),
                variant,
                "site:default",
                "umbfy-block umbfy-component--pricing umbfy-component--variant-" + variant,
                InstanceId: "b0123456789"));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    [Theory]
    [InlineData("three-plans")]
    [InlineData("two-plans")]
    [InlineData("compact")]
    [InlineData("single")]
    [InlineData("minimal")]
    public void CardStyles_MarkTheirList_AndCountTheColumns(string variant) =>
        Assert.Contains($"<ul class=\"umbfy-pricing__plans umbfy-pricing__plans--{variant} umbfy-pricing__plans--cols-3\">", Render(variant), StringComparison.Ordinal);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 4)]
    [InlineData(6, 4)]
    public void Columns_FollowThePlans_UpToFour(int plans, int columns) => Assert.Equal(columns, PricingLayout.Columns(plans));

    [Fact]
    public void APlan_IsAListItem_BadgeNameAndPitchFirst_ThenPriceFeaturesButtons()
    {
        string html = Render("three-plans");
        Assert.Contains("<li class=\"umbfy-pricing__plan is-highlighted\"><div class=\"umbfy-pricing__head\"><p class=\"umbfy-badge umbfy-pricing__badge\">Most popular</p><h3 class=\"umbfy-pricing__name\">Growth</h3></div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("role=\"list", html, StringComparison.Ordinal);

        // A feature that is not included says so to screen readers (it was only struck through).
        Assert.Contains("<li data-included=\"false\"><span class=\"umbfy-visually-hidden\">Not included: </span>SSO</li>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Prices_UseTheCurrencySymbol_AndThePeriodSitsBesideTheAmount()
    {
        Assert.Equal("€29", MarketingValidation.FormatAmount(29, "EUR", English));
        string german = MarketingValidation.FormatAmount(29, "eur", CultureInfo.GetCultureInfo("de-DE")); // the language's own order
        Assert.True(german.StartsWith("29", StringComparison.Ordinal) && german.EndsWith('€'), german);
        Assert.Equal("$9.50", MarketingValidation.FormatAmount(9.5m, "USD", English));
        Assert.Equal("CA$15", MarketingValidation.FormatAmount(15, "CAD", English));
        Assert.Equal("CHF 49", MarketingValidation.FormatAmount(49, "CHF", English)); // a word-like symbol keeps a space
        Assert.Equal("AED 99", MarketingValidation.FormatAmount(99, "AED", English)); // no common symbol: the code
        Assert.Equal("$5", MarketingValidation.FormatAmount(5, "XYZ", English)); // unknown code: USD

        string html = Render("three-plans", [Growth with { YearlyPrice = null }]);
        Assert.Contains("<p class=\"umbfy-pricing__price\"><span class=\"umbfy-pricing__amount\">€29</span><span class=\"umbfy-pricing__period\">per user / month</span></p>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-pricing__amount\">Free</span>", Render("three-plans", [Free]), StringComparison.Ordinal);
    }

    [Fact]
    public void AYearlyPrice_AddsAMonthlyYearlySwitch_OfNativeRadios()
    {
        string html = Render("three-plans", billing: new PricingBilling(YearlyNote: "Save 20%"));

        Assert.Contains("<fieldset class=\"umbfy-pricing__billing\"><legend class=\"umbfy-visually-hidden\">Billing period</legend>", html, StringComparison.Ordinal);
        Assert.Contains("<input class=\"umbfy-pricing__billing-input\" type=\"radio\" name=\"umbfy-billing-b0123456789\" value=\"monthly\" checked><span>Monthly</span>", html, StringComparison.Ordinal);
        Assert.Contains("value=\"yearly\"><span>Yearly</span><span class=\"umbfy-pricing__save\">Save 20%</span>", html, StringComparison.Ordinal);

        // Both prices are written; the stylesheet shows the checked one.
        Assert.Contains("<span data-billing=\"monthly\"><span class=\"umbfy-pricing__amount\">€29</span><span class=\"umbfy-pricing__period\">per user / month</span></span><span data-billing=\"yearly\"><span class=\"umbfy-pricing__amount\">€23</span><span class=\"umbfy-pricing__period\">per user / month</span></span>", html, StringComparison.Ordinal);
        // Plans without a yearly price (Free, Custom) show one price either way.
        Assert.Single(html.Split("data-billing=\"monthly\"")[1..]);

        Assert.Contains("value=\"yearly\" checked>", Render("three-plans", billing: new PricingBilling(StartOnYearly: true)), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-pricing__billing", Render("three-plans", [Free, Custom]), StringComparison.Ordinal);
    }

    [Fact]
    public void AYearlyPrice_UnderPriceText_IsIgnored() =>
        Assert.False((Free with { YearlyPrice = 10 }).HasYearlyPrice);

    [Fact]
    public void Spotlight_PutsTheHighlightedPlanOnTheBrandColour_UnlessItHasItsOwn()
    {
        Assert.Contains("<li class=\"umbfy-pricing__plan is-highlighted umbfy-scheme umbfy-scheme--brand\">", Render("two-plans"), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-scheme--brand", Render("three-plans"), StringComparison.Ordinal);

        PricingPlan own = Growth with { Appearance = new CardAppearance("umbfy-scheme umbfy-scheme--dark", null, null, null) };
        string html = Render("two-plans", [Free, own]);
        Assert.Contains("is-highlighted umbfy-scheme umbfy-scheme--dark\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-scheme--brand", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ComparisonTable_HasAColumnPerPlan_AndARowPerFeature()
    {
        string html = Render("comparison");

        Assert.Contains("<div class=\"umbfy-pricing__compare\" role=\"region\" aria-label=\"Plans\" tabindex=\"0\"><table class=\"umbfy-pricing__table\">", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\" class=\"umbfy-pricing__col is-highlighted\"><p class=\"umbfy-badge umbfy-pricing__badge\">Most popular</p><p class=\"umbfy-pricing__name\">Growth</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<h3", html, StringComparison.Ordinal); // headings are not allowed in table headers

        // Rows in first-listed order; "Storage: …" lines share the row "Storage" (any case) and show their value.
        Assert.True(At(html, ">Up to 3 users</th>") < At(html, ">Storage</th>") && At(html, ">Storage</th>") < At(html, ">SSO</th>") && At(html, ">SSO</th>") < At(html, ">Reporting</th>"));
        Assert.Contains("<tr><th scope=\"row\">Storage</th><td>1 GB</td><td class=\"is-highlighted\">50 GB</td><td>Unlimited</td></tr>", html, StringComparison.Ordinal);
        // SSO: excluded in Starter, missing in Growth, included in Enterprise.
        Assert.Contains("<tr><th scope=\"row\">SSO</th><td><span class=\"umbfy-pricing__mark umbfy-pricing__mark--no\" aria-hidden=\"true\"></span><span class=\"umbfy-visually-hidden\">Not included</span></td><td class=\"is-highlighted\"><span class=\"umbfy-pricing__mark umbfy-pricing__mark--no\"", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-pricing__mark umbfy-pricing__mark--yes\" aria-hidden=\"true\"></span><span class=\"umbfy-visually-hidden\">Included</span></td></tr>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-pricing__plans", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Storage: 10 GB", "Storage", "10 GB")]
    [InlineData("Support", "Support", null)]
    [InlineData("Storage:10 GB", "Storage:10 GB", null)]
    [InlineData("Note: ", "Note:", null)]
    [InlineData("Everything in our Growth plan, plus the following extras: SSO", "Everything in our Growth plan, plus the following extras: SSO", null)]
    public void FeatureLines_SplitIntoLabelAndValue_OnlyWhenTheyReadLikeOne(string text, string label, string? value) =>
        Assert.Equal((label, value), PricingComparison.Split(text));

    [Theory]
    [InlineData("Cards", "three-plans")]
    [InlineData("Spotlight", "two-plans")]
    [InlineData("Comparison Table", "comparison")]
    [InlineData("List", "compact")]
    [InlineData("Single Plan", "single")]
    [InlineData("MINIMAL", "minimal")]
    [InlineData(null, "three-plans")]
    [InlineData("retired", "three-plans")]
    public void StyleNames_AndUnknownStyles_Resolve(string? stored, string expected) =>
        Assert.Equal(expected, PricingLayout.Normalize(stored));

    [Fact]
    public void Registry_ListsEveryStyle_CardsFirst_AndKeepsTheStoredIds()
    {
        Assert.Equal(PricingLayout.Variants, PricingTableComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("three-plans", PricingTableComponent.Instance.DefaultVariantId);
        Assert.Equal("Cards", PricingTableComponent.Instance.SupportedVariants[0].Name);
        Assert.All(PricingTableComponent.Instance.SupportedVariants, v => Assert.True(v.Description.Length > 20, v.Id));
    }

    [Fact]
    public void Schema_AddsTheYearlyFields_WithHelpText()
    {
        var plan = StarterKitComponentSchemaInstaller.ContentLabels.Single(l => l.ElementKey == ComponentSchemaAliases.PricingPlanKey).Labels;
        Assert.Contains("yearlyPrice", plan.Keys);
        Assert.Contains("yearlyBillingPeriod", plan.Keys);
        var section = StarterKitComponentSchemaInstaller.ContentLabels.Single(l => l.ElementKey == ComponentSchemaAliases.PricingContentKey).Labels;
        Assert.Equal(new[] { "monthlyLabel", "plans", "startOnYearly", "yearlyLabel", "yearlyNote" }, section.Keys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Stylesheet_ShowsTheCheckedPrices_AndLaysOutEachStyle()
    {
        Assert.Contains(".umbfy-component--pricing:has(.umbfy-pricing__billing-input[value=\"yearly\"]:checked) .umbfy-pricing__price > [data-billing=\"monthly\"] { display: none; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-pricing__price > [data-billing=\"yearly\"] { display: none; }", Css, StringComparison.Ordinal);
        Assert.Contains("grid-template-areas: \"head features price actions\"", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-pricing__table :is(tbody th, .umbfy-pricing__corner) { position: sticky;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-pricing__plans--minimal { gap: 0; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-component--variant-two-plans", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-component--variant-comparison", Css, StringComparison.Ordinal);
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
