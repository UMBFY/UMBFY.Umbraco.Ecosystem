using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class DraftColorsTests
{
    private static readonly ThemeRecipe Saved = new()
    {
        Colors = new RecipeColors { Primary = "#2F6B3A", Secondary = "#6B4F2A", Background = "warm" },
    };

    [Fact]
    public void ThePalettesColours_ReplaceTheSavedOnes()
    {
        ThemeRecipe draft = DraftColors.Apply(Saved, ThemePaletteCatalog.Find("rose")!.Values().ToDictionary(p => p.Key, p => (string?)p.Value));
        Assert.Equal("#BE123C", draft.Colors.Primary, ignoreCase: true);
        Assert.Equal("#4C0519", draft.Colors.Secondary, ignoreCase: true);
        Assert.Equal("#FFF7F9", draft.Colors.Background, ignoreCase: true);
    }

    [Fact]
    public void OnlyColoursChange()
    {
        ThemeRecipe saved = ThemeRecipe.Parse(Saved.ToJson())!;
        ThemeRecipe draft = DraftColors.Apply(saved, new Dictionary<string, string?> { ["colorPrimary"] = "#1D4ED8" });
        Assert.Equal(WithoutColours(saved), WithoutColours(draft));
        Assert.Equal(saved.Colors.Secondary, draft.Colors.Secondary);
        Assert.Equal("#1D4ED8", draft.Colors.Primary, ignoreCase: true);
    }

    private static string WithoutColours(ThemeRecipe recipe)
    {
        System.Text.Json.Nodes.JsonObject node = System.Text.Json.Nodes.JsonNode.Parse(recipe.ToJson())!.AsObject();
        node.Remove("colors");
        return node.ToJsonString();
    }

    [Theory]
    [InlineData("red; } body { display:none")]
    [InlineData("url(javascript:alert(1))")]
    [InlineData("#12")]
    public void AValueThatIsNotAColour_KeepsTheSavedOne(string value)
    {
        ThemeRecipe draft = DraftColors.Apply(Saved, new Dictionary<string, string?>
        {
            ["colorPrimary"] = value, ["colorSecondary"] = value, ["colorBackground"] = value,
        });
        Assert.Equal("#2F6B3A", draft.Colors.Primary, ignoreCase: true);
        Assert.Equal("#6B4F2A", draft.Colors.Secondary, ignoreCase: true);
        Assert.Equal("warm", draft.Colors.Background);
    }

    [Fact]
    public void AnEmptiedField_IsDerived_ButThePrimaryIsNeverEmpty()
    {
        ThemeRecipe draft = DraftColors.Apply(Saved, new Dictionary<string, string?> { ["colorPrimary"] = "", ["colorSecondary"] = "" });
        Assert.Equal("#2F6B3A", draft.Colors.Primary, ignoreCase: true);
        Assert.NotEqual("#6B4F2A", draft.Colors.Secondary ?? string.Empty, StringComparer.OrdinalIgnoreCase);
    }
}
