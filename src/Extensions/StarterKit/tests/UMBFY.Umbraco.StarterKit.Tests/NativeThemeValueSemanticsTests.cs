using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// ADR-0020 value semantics (issue #432). A native property has five states, and they must not collapse into
/// each other: absent (the property is not installed), empty on a theme nothing has been written to (unmigrated),
/// empty on a theme that holds native values (an explicit clear), an explicit <c>none</c>/<c>0</c>/<c>off</c>
/// (a value), and anything else (a value). Before this, empty always fell back to the stored recipe, so a
/// Custom CSS or Custom JavaScript block — or any other value the backfill had written — could never be removed.
/// </summary>
public sealed class NativeThemeValueSemanticsTests
{
    private static ThemeRecipe Rich() => NativeThemePersistenceTests.FullyCustomised().Normalize();

    /// <summary>Every native alias of a migrated theme, so clearing one is a clear and not an absence.</summary>
    private static Dictionary<string, string?> Migrated(ThemeRecipe recipe) =>
        new(ThemeRecipeProjection.Flatten(recipe), StringComparer.Ordinal);

    private static ThemeRecipe Cleared(string alias, ThemeRecipe previous, string? raw = "")
    {
        Dictionary<string, string?> values = Migrated(previous);
        values[alias] = raw;
        return ThemeRecipeProjection.Project(values, previous);
    }

    // ------------------------------------------------------------------ dropdown picks

    /// <summary>
    /// The backoffice stores a dropdown pick as a one-item array (<c>["square"]</c>). Before this, every choice field
    /// picked in the Theme designer (Button corners, Corners, Shadows, Density…) was dropped and the theme kept its
    /// old value, so "square buttons" still rendered rounded. Every value of every choice field must read the same
    /// whether it is stored bare or as the backoffice stores it.
    /// </summary>
    [Fact]
    public void Every_choice_field_reads_a_backoffice_pick_like_its_bare_value()
    {
        ThemeRecipe previous = Rich();
        int checkedValues = 0;
        foreach (NativeThemeProperty property in NativeThemeProperties.All.Where(p => p.Kind == NativeThemeValueKind.Choice))
        {
            foreach (string value in property.Allowed)
            {
                Dictionary<string, string?> bare = Migrated(previous);
                bare[property.Alias] = value;
                Dictionary<string, string?> picked = Migrated(previous);
                picked[property.Alias] = "[\"" + value + "\"]";

                Assert.True(
                    ThemeRecipeProjection.Project(bare, previous).ToJson() == ThemeRecipeProjection.Project(picked, previous).ToJson(),
                    $"{property.Alias} = [\"{value}\"] did not read as {value}.");
                checkedValues++;
            }
        }

        Assert.True(checkedValues > 50, $"only {checkedValues} choice values were checked");
    }

    [Fact]
    public void Button_corners_picked_in_the_backoffice_reach_the_theme()
    {
        ThemeRecipe previous = Rich();
        Dictionary<string, string?> values = Migrated(previous);
        values["shapeButtons"] = "rounded";
        previous = ThemeRecipeProjection.Project(values, previous);
        Assert.Equal("rounded", previous.Shape.Buttons);
        values["shapeButtons"] = "[\"square\"]";

        Assert.Equal("square", ThemeRecipeProjection.Project(values, previous).Shape.Buttons);

        values["shapeButtons"] = "[]";
        Assert.Equal(new ThemeRecipe().Shape.Buttons, ThemeRecipeProjection.Project(values, previous).Shape.Buttons);
    }

    // ------------------------------------------------------------------ the reported defect

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void CustomCss_And_CustomJs_CanBeRemoved(string? raw)
    {
        ThemeRecipe previous = Rich();
        Assert.False(string.IsNullOrEmpty(previous.CustomCss));
        Assert.False(string.IsNullOrEmpty(previous.CustomJs));

        Dictionary<string, string?> values = Migrated(previous);
        values["customCss"] = raw;
        values["customJs"] = raw;

        ThemeRecipe actual = ThemeRecipeProjection.Project(values, previous);

        Assert.Null(actual.CustomCss);
        Assert.Null(actual.CustomJs);
        // Nothing else moved: a clear is one property, not a reset.
        Assert.Equal(previous.Colors?.Primary, actual.Colors?.Primary);
        Assert.Equal(previous.Type?.BaseSize, actual.Type?.BaseSize);
    }

    [Fact]
    public void RemovedCustomCss_LeavesTheCompiledCss()
    {
        ThemeRecipe previous = Rich();
        string with = ThemeRecipeBuilder.Build(previous, "umbfy.design.test", "Test").ExtraCss;
        Assert.Contains(".umbfy-custom", with, StringComparison.Ordinal);

        string without = ThemeRecipeBuilder.Build(Cleared("customCss", previous), "umbfy.design.test", "Test").ExtraCss;
        Assert.DoesNotContain(".umbfy-custom", without, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ every nullable property

    [Fact]
    public void EveryNativeValue_OfAMigratedTheme_CanBeCleared()
    {
        // The generic form of the defect: for each alias the theme holds a non-default value for, emptying that
        // alias must change that alias's projected value. One alias at a time, so a pass cannot hide behind a
        // wholesale reset.
        ThemeRecipe previous = Rich();
        IReadOnlyDictionary<string, string?> stored = ThemeRecipeProjection.Flatten(previous);
        IReadOnlyDictionary<string, string?> defaults = ThemeRecipeProjection.Flatten(new ThemeRecipe().Normalize());
        List<string> stuck = [];
        int checked_ = 0;

        foreach ((string alias, string? value) in stored)
        {
            if (value is null || string.Equals(value, defaults[alias], StringComparison.Ordinal))
            {
                // Nothing to clear, or clearing it lands on the same value it already has.
                continue;
            }

            checked_++;
            if (string.Equals(ThemeRecipeProjection.Flatten(Cleared(alias, previous))[alias], value, StringComparison.Ordinal))
            {
                stuck.Add(alias);
            }
        }

        Assert.True(checked_ > 50, $"expected the fixture to customise most of the catalogue, checked {checked_}");
        Assert.Empty(stuck);
    }

    [Fact]
    public void ClearingANonNullableValue_ReturnsThePackageDefault_NotThePreviousOne()
    {
        ThemeRecipe previous = Rich();
        ThemeRecipe fresh = new ThemeRecipe().Normalize();

        Assert.Equal(fresh.Type?.BaseSize, Cleared("typeBaseSize", previous).Type?.BaseSize);
        Assert.Equal(fresh.Type?.Scale, Cleared("typeScale", previous).Type?.Scale);
        Assert.Equal(fresh.Type?.HeadingWeight, Cleared("typeHeadingWeight", previous).Type?.HeadingWeight);
        Assert.Equal(fresh.Type?.UppercaseHeadings, Cleared("typeUppercaseHeadings", previous).Type?.UppercaseHeadings);
        Assert.Equal(fresh.Type?.LineHeight, Cleared("typeLineHeight", previous).Type?.LineHeight);
        Assert.Equal(fresh.DarkMode, Cleared("darkMode", previous).DarkMode);
        Assert.Equal(fresh.Colors?.Primary, Cleared("colorPrimary", previous).Colors?.Primary);
        Assert.Equal(fresh.Shape?.Corners, Cleared("shapeCorners", previous).Shape?.Corners);
        Assert.Equal(fresh.Layout?.Width, Cleared("layoutWidth", previous).Layout?.Width);
        Assert.Equal(fresh.Fonts?.Hosting, Cleared("fontHosting", previous).Fonts?.Hosting);
    }

    [Fact]
    public void ClearingANullableValue_UnsetsIt()
    {
        ThemeRecipe previous = Rich();

        Assert.Null(Cleared("spacingSection", previous).Spacing?.Section);
        Assert.Null(Cleared("motionHoverLift", previous).Motion?.HoverLift);
        Assert.Null(Cleared("logoHeight", previous).Logo?.Height);
        Assert.Null(Cleared("breakpointPreset", previous).Breakpoints?.Preset);
        Assert.Null(Cleared("colorSecondary", previous).Colors?.Secondary);
    }

    // ------------------------------------------------------------------ what a clear is not

    [Fact]
    public void AnAbsentProperty_IsUnmigrated_AndKeepsTheStoredValue()
    {
        // The property is not on the document type (an older site, or the install has not run): the stored
        // recipe is all there is to go on.
        ThemeRecipe previous = Rich();
        Dictionary<string, string?> values = Migrated(previous);
        values.Remove("customCss");
        values.Remove("spacingSection");

        ThemeRecipe actual = ThemeRecipeProjection.Project(values, previous);

        Assert.Equal(previous.CustomCss, actual.CustomCss);
        Assert.Equal(previous.Spacing?.Section, actual.Spacing?.Section);
    }

    [Fact]
    public void AThemeWhoseNativePropertiesAreAllEmpty_IsUnmigrated_AndKeepsEverything()
    {
        // The properties exist but the backfill has not reached this theme (or failed for it). An upgrade must
        // not reset it to defaults just because an editor pressed save.
        ThemeRecipe previous = Rich();
        Dictionary<string, string?> empty = new(StringComparer.Ordinal);
        foreach (string alias in NativeThemeProperties.Aliases)
        {
            empty[alias] = alias.Length % 2 == 0 ? "" : null;
        }

        ThemeRecipe actual = ThemeRecipeProjection.Project(empty, previous);

        Assert.Equal(previous.ToJson(), actual.ToJson());
    }

    [Fact]
    public void OneNativeValue_MakesTheThemeMigrated_SoTheRestAreClears()
    {
        // The honest reading of "the native properties are authoritative": once the node holds a value, the
        // empty fields next to it are the editor's choices.
        ThemeRecipe previous = Rich();
        Dictionary<string, string?> values = new(StringComparer.Ordinal);
        foreach (string alias in NativeThemeProperties.Aliases)
        {
            values[alias] = "";
        }

        values["colorPrimary"] = "#101010";

        ThemeRecipe actual = ThemeRecipeProjection.Project(values, previous);

        Assert.Equal("#101010", actual.Colors?.Primary);
        Assert.Null(actual.CustomCss);
        Assert.Null(actual.Spacing?.Section);
        Assert.Equal(new ThemeRecipe().Normalize().Type?.Scale, actual.Type?.Scale);
        // Parts with no native owner are still carried forward, whatever the values say.
        Assert.Equal(previous.Buttons?.ToString(), actual.Buttons?.ToString());
        Assert.Equal(previous.Overrides, actual.Overrides);
    }

    [Theory]
    [InlineData("motionHoverLift", "none")]
    [InlineData("typeLinkUnderline", "none")]
    [InlineData("logoHeight", "48")]
    [InlineData("typeUppercaseHeadings", "0")]
    [InlineData("logoShowName", "0")]
    public void AnExplicitNoneOrZeroOrOff_IsAValue(string alias, string raw)
    {
        ThemeRecipe previous = Rich();
        ThemeRecipe actual = Cleared(alias, previous, raw);
        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(actual);

        // "none", "off" and a toggle's "0" are choices; a size is still clamped to its supported range.
        Assert.Equal(raw, flat[alias]);
    }

    [Theory]
    [InlineData("typeBaseSize", "huge")]
    [InlineData("logoHeight", "not-a-number")]
    [InlineData("typeUppercaseHeadings", "yes-please")]
    [InlineData("logoShowName", "maybe")]
    public void AnUnreadableNumberOrToggle_KeepsTheStoredValue(string alias, string raw)
    {
        // A corrupt or hand-edited value is not a clear: it must not turn a setting off or zero a size.
        ThemeRecipe previous = Rich();
        IReadOnlyDictionary<string, string?> before = ThemeRecipeProjection.Flatten(previous);

        Assert.Equal(before[alias], ThemeRecipeProjection.Flatten(Cleared(alias, previous, raw))[alias]);
    }

    // ------------------------------------------------------------------ migration and write paths

    [Fact]
    public void Migration_IsIdempotent_AndChangesNothing()
    {
        // What the backfill does, twice: write the recipe onto the natives, then project. The design must come
        // back byte-identical, or an upgrade would silently restyle every site.
        ThemeRecipe previous = Rich();

        ThemeRecipe once = ThemeRecipeProjection.Project(Migrated(previous), previous);
        ThemeRecipe twice = ThemeRecipeProjection.Project(Migrated(once), once);

        Assert.Equal(previous.ToJson(), once.ToJson());
        Assert.Equal(previous.ToJson(), twice.ToJson());
    }

    [Fact]
    public void EveryPreset_SurvivesTheNativeRoute()
    {
        // The starter-site importer seeds a new theme by writing the preset onto the native properties and
        // letting the save handler derive the snapshot. A preset holding a part no native property owns would be
        // lost that way, so each one has to round-trip through Flatten.
        foreach (ThemeRecipePreset preset in ThemeRecipePresets.All)
        {
            ThemeRecipe expected = preset.Recipe.Normalize();
            ThemeRecipe actual = ThemeRecipeProjection.Project(ThemeRecipeProjection.Flatten(expected), null);

            Assert.Equal(expected.ToJson(), actual.ToJson());
        }
    }

    /// <summary>
    /// THEME-R05 meets ADR-0020: the Section Style collection follows the same three states as every scalar —
    /// absent or unmigrated keeps the stored registry, an emptied collection on a migrated theme clears it.
    /// </summary>
    [Fact]
    public void ClearingTheSectionStyleCollection_EmptiesTheRegistry_OnlyOnAMigratedTheme()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Old" }] },
        }.Normalize();

        // Nothing written natively: the collection is unmigrated, so the stored registry stands.
        ThemeRecipe unmigrated = ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { [SiteBuilderAliases.ThemeSectionStyles] = string.Empty },
            previous);
        Assert.Equal("umbfy-s1", Assert.Single(unmigrated.Sections!.Styles!).Id);

        // One native value makes the theme migrated: the emptied collection is now a choice.
        ThemeRecipe cleared = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["colorPrimary"] = "#123456",
                [SiteBuilderAliases.ThemeSectionStyles] = string.Empty,
            },
            previous);
        // Normalize folds an empty registry to null — that is how "no section styles" is stored.
        Assert.True(cleared.Sections is null || cleared.Sections.IsEmpty);
    }
}
