using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// THEME-R03 / V1 issue #433: one editable spacing scale behind every role, and an explicit none that is a
/// value rather than an absence.
/// </summary>
public sealed class SpacingScaleThemeTests
{
    private static IReadOnlyList<(string Id, string Value)> Tokens(RecipeSpacing spacing)
    {
        ThemeRecipe recipe = new ThemeRecipe { Spacing = spacing }.Normalize();
        SpacingScale scale = ThemeRecipeBuilder.Spacing(
            recipe.Layout.Density, recipe.Spacing?.Unit, recipe.Spacing?.BaseStep);

        return [.. ThemeRecipeBuilder.SemanticValues(recipe, scale, ShadowScale.NeutralDefaults, "#111111")];
    }

    private static string Token(RecipeSpacing spacing, string id) =>
        Tokens(spacing).Single(t => t.Id == id).Value;

    // ------------------------------------------------------------------ the editable step

    [Fact]
    public void The_default_scale_is_the_canonical_one()
    {
        Assert.Equal(SpacingScale.NeutralDefaults, ThemeRecipeBuilder.Spacing("balanced"));
        Assert.Equal(SpacingScale.NeutralDefaults, ThemeRecipeBuilder.Spacing("balanced", null, null));
        Assert.Equal(
            SpacingScale.NeutralDefaults,
            ThemeRecipeBuilder.Spacing("balanced", null, RecipeSpacing.CanonicalBaseStep));
    }

    [Theory]
    [InlineData(2, "0.5rem", "2rem")]
    [InlineData(4, "1rem", "4rem")]
    [InlineData(6, "1.5rem", "6rem")]
    [InlineData(8, "2rem", "8rem")]
    public void The_step_scales_the_whole_scale(int px, string space4, string space16)
    {
        SpacingScale scale = ThemeRecipeBuilder.Spacing("balanced", null, px);

        Assert.Equal(space4, scale.ResolveStep(4));
        Assert.Equal(space16, scale.ResolveStep(16));
        Assert.Equal("0", scale.ResolveStep(0));
    }

    [Fact]
    public void A_step_outside_the_supported_range_is_clamped()
    {
        Assert.Equal(
            ThemeRecipeBuilder.Spacing("balanced", null, RecipeSpacing.MinBaseStep),
            ThemeRecipeBuilder.Spacing("balanced", null, -10));
        Assert.Equal(
            ThemeRecipeBuilder.Spacing("balanced", null, RecipeSpacing.MaxBaseStep),
            ThemeRecipeBuilder.Spacing("balanced", null, 400));

        Assert.Equal(
            RecipeSpacing.MaxBaseStep,
            new RecipeSpacing { BaseStep = 400 }.Normalize().BaseStep);
        Assert.Null(new RecipeSpacing().Normalize().BaseStep);
    }

    [Fact]
    public void The_step_still_combines_with_density_and_tightness()
    {
        // 6px step, airy density: the large steps take the density factor on top of the step.
        Assert.Equal("7.5rem", ThemeRecipeBuilder.Spacing("airy", null, 6).ResolveStep(16));

        // ... and the small steps take the tightness factor.
        Assert.Equal("1.6875rem", ThemeRecipeBuilder.Spacing("balanced", "roomy", 6).ResolveStep(4));
    }

    // ------------------------------------------------------------------ none is a value

    [Fact]
    public void An_explicit_none_is_zero_for_every_role_that_offers_it()
    {
        Assert.Equal("0", Token(new RecipeSpacing { Section = "none" }, SemanticTokens.SectionSpace));
        Assert.Equal("0", Token(new RecipeSpacing { CardPadding = "none" }, SemanticTokens.CardPadding));
        Assert.Equal("0", Token(new RecipeSpacing { CardPadding = "none" }, SemanticTokens.CardPaddingLarge));
        Assert.Equal("0", Token(new RecipeSpacing { Gap = "none" }, SemanticTokens.CardGap));
        Assert.Equal("0", Token(new RecipeSpacing { Gap = "none" }, SemanticTokens.ColumnsGap));
        Assert.Equal("0", Token(new RecipeSpacing { Rhythm = "none" }, SemanticTokens.StackGap));
    }

    [Fact]
    public void None_is_distinct_from_inherit()
    {
        // Inherit: the role contributes no token at all, so the stylesheet's own default stands.
        Assert.DoesNotContain(Tokens(new RecipeSpacing()), t => t.Id == SemanticTokens.SectionSpace);

        // None: the role contributes zero.
        Assert.Equal("0", Token(new RecipeSpacing { Section = "none" }, SemanticTokens.SectionSpace));

        // And a value is still a value.
        Assert.NotEqual("0", Token(new RecipeSpacing { Section = "comfortable" }, SemanticTokens.SectionSpace));
    }

    [Fact]
    public void None_survives_normalisation_for_every_role_that_offers_it()
    {
        RecipeSpacing spacing = new RecipeSpacing
        {
            Section = "none",
            Gutter = "none",
            CardPadding = "none",
            Gap = "none",
            Rhythm = "none",
        }.Normalize();

        Assert.Equal("none", spacing.Section);
        Assert.Equal("none", spacing.Gutter);
        Assert.Equal("none", spacing.CardPadding);
        Assert.Equal("none", spacing.Gap);
        Assert.Equal("none", spacing.Rhythm);

        // Overall tightness and the mobile factor keep their own vocabularies.
        Assert.Null(new RecipeSpacing { Unit = "none" }.Normalize().Unit);
        Assert.Null(new RecipeSpacing { Mobile = "none" }.Normalize().Mobile);
    }

    [Fact]
    public void Every_role_offers_the_values_the_theme_accepts()
    {
        foreach ((string set, string[] expected) in new[]
        {
            ("section-padding", new[] { "none", "compact", "comfortable", "spacious", "extra" }),
            ("gutter", ["none", "tight", "standard", "roomy"]),
            ("card-padding", ["none", "compact", "comfortable", "spacious"]),
            ("grid-gap", ["none", "tight", "standard", "loose"]),
            ("rhythm", ["none", "tight", "normal", "relaxed"]),
        })
        {
            IReadOnlyList<string> values = ThemeChoiceSets.All.Single(s => s.Id == set).Values;
            Assert.Equal(expected, values);

            foreach (string value in values)
            {
                RecipeSpacing spacing = set switch
                {
                    "section-padding" => new RecipeSpacing { Section = value },
                    "gutter" => new RecipeSpacing { Gutter = value },
                    "card-padding" => new RecipeSpacing { CardPadding = value },
                    "grid-gap" => new RecipeSpacing { Gap = value },
                    _ => new RecipeSpacing { Rhythm = value },
                };

                Assert.False(spacing.Normalize().IsEmpty);
            }
        }
    }

    // ------------------------------------------------------------------ persistence

    [Fact]
    public void The_step_is_a_native_property_that_round_trips_and_can_be_cleared()
    {
        Assert.Contains(NativeThemeProperties.All, p => p.Alias == "spacingBase" && p.RecipePath == "Spacing.BaseStep");

        ThemeRecipe stored = new ThemeRecipe { Spacing = new RecipeSpacing { BaseStep = 6 } }.Normalize();
        Dictionary<string, string?> values = new(ThemeRecipeProjection.Flatten(stored), StringComparer.Ordinal);
        Assert.Equal("6", values["spacingBase"]);
        Assert.Equal(6, ThemeRecipeProjection.Project(values, stored).Spacing?.BaseStep);

        values["spacingBase"] = string.Empty;
        Assert.Null(ThemeRecipeProjection.Project(values, stored).Spacing?.BaseStep);

        // An unreadable value changes nothing.
        values["spacingBase"] = "six";
        Assert.Equal(6, ThemeRecipeProjection.Project(values, stored).Spacing?.BaseStep);
    }
}
