using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 Phase 2: the design-system pages are generated from the same catalogues the theme is, so a style added to
/// a catalogue appears on these pages without anyone editing them. These tests hold that link: they assert the
/// pages against the catalogues, not against a copied list.
/// </summary>
public sealed class ShowcaseDesignSystemTests
{
    private static BlueprintPage Design()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        ShowcasePlan plan = new ShowcaseBlueprintBuilder(registry, new EmbeddedStarterSiteCatalog()).Build();
        return plan.Pages.Single().Children.Single(p => p.Name == "Design system");
    }

    private static string Json(BlueprintPage page) =>
        string.Join('\n', page.SelfAndDescendants().Select(p => p.Blocks.ToJsonString()))
            .Replace("\\u003C", "<", StringComparison.Ordinal)
            .Replace("\\u003E", ">", StringComparison.Ordinal);

    [Fact]
    public void TheDesignSystem_IsOnePageWithOneChildPerTopic_AllHiddenFromSearchEngines()
    {
        BlueprintPage design = Design();

        Assert.Equal(
            ["Colours and schemes", "Typography", "Buttons", "Sections and spacing", "Backgrounds and motion", "Intro and outro"],
            design.Children.Select(c => c.Name));
        foreach (BlueprintPage page in design.SelfAndDescendants())
        {
            Assert.True(page.Values[SiteBuilder.SiteBuilderAliases.NoIndex]!.GetValue<bool>());
        }
    }

    [Fact]
    public void EveryBuiltInButtonStyle_IsShown()
    {
        string json = Json(Design());
        foreach (DesignButtonStyle style in ButtonStyleCatalog.BuiltIn)
        {
            Assert.Contains($"\"style\":\"{style.Id}\"", json);
        }
    }

    [Fact]
    public void EverySpacingPreset_IsShown()
    {
        string json = Json(Design());
        foreach (SpacingPreset preset in Enum.GetValues<SpacingPreset>())
        {
            Assert.Contains($"\"preset\":\"{preset.ToString().ToLowerInvariant()}\"", json);
        }
    }

    [Fact]
    public void EveryTypographyRole_IsNamed()
    {
        string json = Json(Design());
        foreach (TypographyRoles.TypographyRole role in TypographyRoles.All)
        {
            Assert.Contains(role.Id, json);
        }
    }

    /// <summary>
    /// The bands are semantic tokens, never literal colours: that is what makes a theme change show here without
    /// the pages being rebuilt.
    /// </summary>
    [Fact]
    public void TheColourBands_UseSemanticTokens_AndNoHardCodedColour()
    {
        string json = Json(Design());

        Assert.Contains($"\"colorTokenId\":\"{DesignTokenIds.ColorSurfaceInverse}\"", json);
        Assert.Contains($"\"colorTokenId\":\"{DesignTokenIds.ColorPrimary}\"", json);
        Assert.DoesNotMatch("#[0-9a-fA-F]{3,8}", json);
    }

    [Fact]
    public void MotionAndParallax_AreShownThroughTheOneDesignSetting()
    {
        string json = Json(Design());

        foreach (string strength in new[] { "subtle", "medium", "strong" })
        {
            Assert.Contains($"\"parallax\":\"{strength}\"", json);
        }

        Assert.Contains("\"animation\":\"stagger\"", json);
    }

    [Fact]
    public void TheSemanticSpecimen_CoversEveryHeadingLevel_AndTheTextElements()
    {
        string json = Json(Design());

        // Level one is the page's own title: a specimen that wrote a second <h1> would leave the page with two.
        Assert.DoesNotContain("<h1>", json);
        for (int level = 2; level <= 6; level++)
        {
            Assert.Contains($"<h{level}>", json);
        }

        Assert.Contains("<blockquote>", json);
        Assert.Contains("<ol>", json);
        Assert.Contains("<ul>", json);
    }

    /// <summary>
    /// Regression: the text component keeps its copy in a rich-text <c>body</c>. A block that wrote
    /// <c>description</c> instead lost that copy silently at install time (warned, then skipped).
    /// </summary>
    [Fact]
    public void NoTextBlock_WritesCopyToAPropertyTheTextComponentDoesNotHave()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        ShowcasePlan plan = new ShowcaseBlueprintBuilder(registry, new EmbeddedStarterSiteCatalog()).Build();

        foreach (BlueprintPage page in plan.Pages.SelectMany(p => p.SelfAndDescendants()))
        {
            foreach (JsonObject block in Blocks(page.Blocks))
            {
                if (block["type"]?.GetValue<string>() == "text")
                {
                    Assert.Null(block["description"]);
                }
            }
        }
    }

    private static IEnumerable<JsonObject> Blocks(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                yield return obj;
                foreach (JsonObject child in obj.SelectMany(pair => Blocks(pair.Value)))
                {
                    yield return child;
                }

                break;
            case JsonArray array:
                foreach (JsonObject child in array.SelectMany(Blocks))
                {
                    yield return child;
                }

                break;
        }
    }
}
