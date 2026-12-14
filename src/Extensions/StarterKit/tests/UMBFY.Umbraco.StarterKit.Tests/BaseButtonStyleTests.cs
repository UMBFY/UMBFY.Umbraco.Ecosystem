using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: the Base Button is a real, editable style owned by native fields on the Buttons tab, and a
/// named button style that leaves a field empty inherits it — which is what the Theme Designer has always told
/// the editor, and what it did not do until now.
/// </summary>
public sealed class BaseButtonStyleTests
{
    private const string BaseId = StyleRegistry.ButtonDefaultId;

    private static Dictionary<string, string?> Migrated(ThemeRecipe recipe) =>
        new(ThemeRecipeProjection.Flatten(recipe), StringComparer.Ordinal);

    private static ThemeRecipe Project(Dictionary<string, string?> values, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(values, previous);

    private static RecipeButtonStyle BaseOf(ThemeRecipe recipe) =>
        Assert.Single(recipe.Buttons?.Styles ?? [], s => s.Id == BaseId);

    private static RecipeButtonStyle Named(ThemeRecipe recipe, string id) =>
        Assert.Single(recipe.Buttons?.Styles ?? [], s => s.Id == id);

    /// <summary>A Button Style collection holding one entry, with only the fields given set.</summary>
    internal static string Collection(Guid key, string name, params (string Alias, string Value)[] fields)
    {
        JsonArray values = [new JsonObject { ["alias"] = SiteBuilderAliases.ButtonStyleName, ["value"] = name }];
        foreach ((string alias, string value) in fields)
        {
            values.Add(new JsonObject { ["alias"] = alias, ["value"] = value });
        }

        JsonObject block = new()
        {
            ["layout"] = new JsonObject
            {
                ["Umbraco.BlockList"] = new JsonArray { new JsonObject { ["contentKey"] = key.ToString() } },
            },
            ["contentData"] = new JsonArray
            {
                new JsonObject
                {
                    ["key"] = key.ToString(),
                    ["contentTypeKey"] = Guid.NewGuid().ToString(),
                    ["values"] = values,
                },
            },
            ["settingsData"] = new JsonArray(),
            ["expose"] = new JsonArray(),
        };

        return block.ToJsonString(new JsonSerializerOptions());
    }

    // ------------------------------------------------------------------ the base is owned by native fields

    [Fact]
    public void TheBase_IsReadFromItsOwnNativeFields()
    {
        RecipeButtonStyle @base = BaseOf(Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseScheme"] = "accent",
            ["buttonBaseShape"] = "pill",
            ["buttonBaseSize"] = "roomy",
            ["buttonBaseCase"] = "uppercase",
            ["buttonBaseWeight"] = "bold",
        }));

        Assert.Equal("outline", @base.Base);
        Assert.Equal("accent", @base.Scheme);
        Assert.Equal("pill", @base.Shape);
        Assert.Equal("roomy", @base.Size);
        Assert.Equal("uppercase", @base.Case);
        Assert.Equal("bold", @base.Weight);
        Assert.Equal(ButtonStyleCatalog.DefaultName, @base.Name);
    }

    /// <summary>
    /// Unlike the section registry, the button registry has always stored its base: RecipeButtons.Normalize
    /// inserts it. A theme that never edited the base therefore keeps exactly the entry it had — the model's own
    /// solid brand button — so an upgrade changes neither the stored snapshot nor the compiled CSS.
    /// </summary>
    [Fact]
    public void AThemeThatNeverEditedTheBase_KeepsTheModelsOwnBase()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal));

        RecipeButtonStyle @base = BaseOf(recipe);
        Assert.Equal("solid", @base.Base);
        Assert.Equal("brand", @base.Scheme);
        Assert.Null(@base.Shape);
        Assert.Null(@base.Size);
        Assert.Null(@base.Case);
        Assert.Null(@base.Weight);
        Assert.Contains(ButtonStyleCatalog.For(recipe), s => s.Id == BaseId);
    }

    [Fact]
    public void TheBase_RoundTripsThroughFlatten()
    {
        ThemeRecipe previous = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "ghost",
            ["buttonBaseScheme"] = "neutral-dark",
            ["buttonBaseShape"] = "square",
            ["buttonBaseWeight"] = "semibold",
        });

        RecipeButtonStyle @base = BaseOf(Project(Migrated(previous), previous));
        RecipeButtonStyle stored = BaseOf(previous);

        Assert.Equal(stored.Base, @base.Base);
        Assert.Equal(stored.Scheme, @base.Scheme);
        Assert.Equal(stored.Shape, @base.Shape);
        Assert.Equal(stored.Size, @base.Size);
        Assert.Equal(stored.Case, @base.Case);
        Assert.Equal(stored.Weight, @base.Weight);
    }

    [Fact]
    public void TheBase_SurvivesAnEmptiedCollection()
    {
        ThemeRecipe previous = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseShape"] = "pill",
        });

        Dictionary<string, string?> values = Migrated(previous);
        values[SiteBuilderAliases.ThemeButtonStyles] = string.Empty;

        RecipeButtonStyle only = Assert.Single(Project(values, previous).Buttons?.Styles ?? []);

        Assert.Equal(BaseId, only.Id);
        Assert.Equal("outline", only.Base);
        Assert.Equal("pill", only.Shape);
    }

    [Fact]
    public void TheBase_CanBeClearedFieldByField()
    {
        ThemeRecipe previous = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseShape"] = "pill",
        });

        Dictionary<string, string?> values = Migrated(previous);
        values["buttonBaseShape"] = string.Empty;

        RecipeButtonStyle @base = BaseOf(Project(values, previous));

        Assert.Null(@base.Shape);
        Assert.Equal("outline", @base.Base);
    }

    // ------------------------------------------------------------------ inheritance

    [Fact]
    public void ANamedStyle_InheritsEveryFieldItLeavesEmpty()
    {
        Guid key = Guid.NewGuid();
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseScheme"] = "accent",
            ["buttonBaseShape"] = "pill",
            ["buttonBaseSize"] = "roomy",
            ["buttonBaseCase"] = "uppercase",
            ["buttonBaseWeight"] = "bold",
            [SiteBuilderAliases.ThemeButtonStyles] = Collection(key, "Quote CTA"),
        };

        RecipeButtonStyle named = Named(Project(values), StyleRegistry.ButtonIdFor(key));

        Assert.Equal("Quote CTA", named.Name);
        Assert.Equal("outline", named.Base);
        Assert.Equal("accent", named.Scheme);
        Assert.Equal("pill", named.Shape);
        Assert.Equal("roomy", named.Size);
        Assert.Equal("uppercase", named.Case);
        Assert.Equal("bold", named.Weight);
    }

    [Fact]
    public void AnOwnValue_Overrides_TheBase()
    {
        Guid key = Guid.NewGuid();
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseShape"] = "pill",
            ["buttonBaseCase"] = "uppercase",
            [SiteBuilderAliases.ThemeButtonStyles] = Collection(
                key,
                "Quote CTA",
                (SiteBuilderAliases.ButtonStyleBase, "solid"),
                (SiteBuilderAliases.ButtonStyleShape, "square"),
                (SiteBuilderAliases.ButtonStyleCase, "normal")),
        };

        RecipeButtonStyle named = Named(Project(values), StyleRegistry.ButtonIdFor(key));

        Assert.Equal("solid", named.Base);
        Assert.Equal("square", named.Shape);
        // "normal" is a decision, not an absence: it does not inherit the base's uppercase.
        Assert.Equal("normal", named.Case);
    }

    [Fact]
    public void WithNoBase_ANamedStyle_KeepsTheModelsOwnDefaults()
    {
        Guid key = Guid.NewGuid();
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            [SiteBuilderAliases.ThemeButtonStyles] = Collection(key, "Quote CTA"),
        };

        RecipeButtonStyle named = Named(Project(values), StyleRegistry.ButtonIdFor(key));

        Assert.Equal("solid", named.Base);
        Assert.Equal("brand", named.Scheme);
        Assert.Null(named.Shape);
        Assert.Null(named.Size);
    }

    // ------------------------------------------------------------------ what the site renders

    [Fact]
    public void AnEditedBase_EmitsItsOwnRuleBlock()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "outline",
            ["buttonBaseShape"] = "pill",
        });

        string css = ButtonStyleCatalog.Css(recipe.Buttons);

        Assert.Contains("umbfy-btn--" + BaseId, css, StringComparison.Ordinal);
        Assert.Contains("border-radius", css, StringComparison.Ordinal);
    }

    /// <summary>An unedited base compiles to what it always compiled to: no corner, padding, case or weight.</summary>
    [Fact]
    public void AnUneditedBase_EmitsTheSameRuleItAlwaysDid()
    {
        string css = ButtonStyleCatalog.Css(Project(new Dictionary<string, string?>(StringComparer.Ordinal)).Buttons);

        Assert.Contains("umbfy-btn--" + BaseId, css, StringComparison.Ordinal);
        Assert.DoesNotContain("border-radius", css, StringComparison.Ordinal);
        Assert.DoesNotContain("text-transform", css, StringComparison.Ordinal);
        Assert.Equal(ButtonStyleCatalog.Css(new RecipeButtons().Normalize()), css);
    }

    [Fact]
    public void TheCss_IsDeterministic()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["buttonBaseBase"] = "ghost",
            [SiteBuilderAliases.ThemeButtonStyles] = Collection(Guid.NewGuid(), "Quote CTA"),
        });

        Assert.Equal(ButtonStyleCatalog.Css(recipe.Buttons), ButtonStyleCatalog.Css(recipe.Buttons));
    }
}
