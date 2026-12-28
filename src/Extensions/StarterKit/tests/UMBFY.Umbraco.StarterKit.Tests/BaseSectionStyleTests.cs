using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: the Base Content Section is a real, editable style, owned by native fields on the Sections tab
/// rather than by an entry in the registry, so it cannot be deleted, renamed or reordered. Every named style
/// inherits from it one property at a time, and an explicit choice — <c>none</c> included — always wins.
/// </summary>
public sealed class BaseSectionStyleTests
{
    private const string BaseId = StyleRegistry.SectionDefaultId;

    private static Dictionary<string, string?> Migrated(ThemeRecipe recipe) =>
        new(ThemeRecipeProjection.Flatten(recipe), StringComparer.Ordinal);

    private static ThemeRecipe Project(Dictionary<string, string?> values, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(values, previous);

    private static RecipeSectionStyle BaseOf(ThemeRecipe recipe) =>
        Assert.Single(recipe.Sections?.Styles?.Where(s => s.Id == BaseId) ?? []);

    private static ThemeRecipe WithNamedStyle(RecipeSectionStyle style) => new()
    {
        Sections = new RecipeSections { NextId = 2, Styles = [style] },
    };

    // ------------------------------------------------------------------ the base is owned by native fields

    [Fact]
    public void TheBase_IsReadFromItsOwnNativeFields()
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["sectionBaseScheme"] = "neutral-dark",
            ["sectionBasePadding"] = "spacious",
            ["sectionBaseRadius"] = "large",
            ["sectionBaseAlign"] = "center",
        };

        RecipeSectionStyle @base = BaseOf(Project(values));

        Assert.Equal("neutral-dark", @base.Scheme);
        Assert.Equal("spacious", @base.Padding);
        Assert.Equal("large", @base.Radius);
        Assert.Equal("center", @base.Align);
        Assert.Equal(SectionStyleCatalog.DefaultName, @base.Name);
    }

    [Fact]
    public void TheBase_IsAlwaysFirst_AndSurvivesAnEmptiedRegistry()
    {
        ThemeRecipe previous = new()
        {
            Sections = new RecipeSections
            {
                NextId = 2,
                Styles =
                [
                    new RecipeSectionStyle { Id = BaseId, Name = SectionStyleCatalog.DefaultName, Padding = "spacious" },
                    new RecipeSectionStyle { Id = StyleRegistry.SectionId(1), Name = "Dark band", Scheme = "neutral-dark" },
                ],
            },
        };

        // The editor empties the collection: the named styles go, the base does not.
        Dictionary<string, string?> values = Migrated(previous);
        values[SiteBuilderAliases.ThemeSectionStyles] = string.Empty;

        ThemeRecipe actual = Project(values, previous);

        RecipeSectionStyle only = Assert.Single(actual.Sections?.Styles ?? []);
        Assert.Equal(BaseId, only.Id);
        Assert.Equal("spacious", only.Padding);
    }

    [Fact]
    public void TheBase_RoundTripsThroughFlatten()
    {
        ThemeRecipe previous = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["sectionBaseScheme"] = "brand",
            ["sectionBaseGradientFrom"] = "brand",
            ["sectionBaseGradientTo"] = "accent",
            ["sectionBaseGradientAngle"] = "90",
            ["sectionBasePadding"] = "compact",
            ["sectionBaseBorder"] = "thin",
            ["sectionBaseRadius"] = "small",
            ["sectionBaseShadow"] = "soft",
            ["sectionBaseAlign"] = "left",
        });

        // The upgrade path: a stored recipe is flattened back onto the native fields.
        RecipeSectionStyle @base = BaseOf(Project(Migrated(previous), previous));

        RecipeSectionStyle stored = BaseOf(previous);
        Assert.Equal(stored.Scheme, @base.Scheme);
        Assert.Equal(stored.GradientFrom, @base.GradientFrom);
        Assert.Equal(stored.GradientTo, @base.GradientTo);
        Assert.Equal(stored.GradientAngle, @base.GradientAngle);
        Assert.Equal(stored.Padding, @base.Padding);
        Assert.Equal(stored.Border, @base.Border);
        Assert.Equal(stored.Radius, @base.Radius);
        Assert.Equal(stored.Shadow, @base.Shadow);
        Assert.Equal(stored.Align, @base.Align);
    }

    [Fact]
    public void TheBase_CanBeClearedFieldByField()
    {
        ThemeRecipe previous = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["sectionBaseScheme"] = "neutral-dark",
            ["sectionBasePadding"] = "spacious",
        });

        Dictionary<string, string?> values = Migrated(previous);
        values["sectionBaseScheme"] = string.Empty;

        RecipeSectionStyle @base = BaseOf(Project(values, previous));

        Assert.Null(@base.Scheme);
        Assert.Equal("spacious", @base.Padding);
    }

    // ------------------------------------------------------------------ inheritance

    [Fact]
    public void AnEmptyFieldOfANamedStyle_TakesTheBasesValue()
    {
        RecipeSectionStyle @base = new()
        {
            Id = BaseId,
            Name = SectionStyleCatalog.DefaultName,
            Scheme = "neutral-dark",
            Padding = "spacious",
            Border = "thin",
            Radius = "large",
            Shadow = "soft",
            Align = "center",
        };
        RecipeSectionStyle named = new() { Id = StyleRegistry.SectionId(1), Name = "Quote" };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, named);

        Assert.Equal("neutral-dark", resolved.Scheme);
        Assert.Equal("spacious", resolved.Padding);
        Assert.Equal("thin", resolved.Border);
        Assert.Equal("large", resolved.Radius);
        Assert.Equal("soft", resolved.Shadow);
        Assert.Equal("center", resolved.Align);
        Assert.Equal("Quote", resolved.Name);
        Assert.Equal(StyleRegistry.SectionId(1), resolved.Id);
    }

    [Fact]
    public void AnExplicitNone_IsAValue_AndDoesNotInherit()
    {
        RecipeSectionStyle @base = new() { Id = BaseId, Padding = "spacious", Shadow = "soft", Border = "thin" };
        RecipeSectionStyle named = new()
        {
            Id = StyleRegistry.SectionId(1),
            Name = "Flush",
            Padding = "none",
            Shadow = "none",
            Border = "none",
        };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, named);

        Assert.Equal("none", resolved.Padding);
        Assert.Equal("none", resolved.Shadow);
        Assert.Equal("none", resolved.Border);
    }

    [Fact]
    public void AnOwnValue_Overrides_TheBase()
    {
        RecipeSectionStyle @base = new() { Id = BaseId, Scheme = "neutral-dark", Padding = "spacious" };
        RecipeSectionStyle named = new() { Id = StyleRegistry.SectionId(1), Scheme = "brand", Padding = "compact" };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, named);

        Assert.Equal("brand", resolved.Scheme);
        Assert.Equal("compact", resolved.Padding);
    }

    [Fact]
    public void AGradient_IsInheritedAsAPair_OrNotAtAll()
    {
        RecipeSectionStyle @base = new()
        {
            Id = BaseId,
            GradientFrom = "brand",
            GradientTo = "accent",
            GradientAngle = 90,
        };

        // No gradient of its own: it takes both ends and the angle.
        RecipeSectionStyle inherited = SectionStyleCatalog.Inherit(@base, new RecipeSectionStyle { Id = "umbfy-s1" });
        Assert.Equal("brand", inherited.GradientFrom);
        Assert.Equal("accent", inherited.GradientTo);
        Assert.Equal(90, inherited.GradientAngle);

        // Its own pair: nothing of the base's gradient leaks in.
        RecipeSectionStyle own = SectionStyleCatalog.Inherit(
            @base,
            new RecipeSectionStyle { Id = "umbfy-s2", GradientFrom = "neutral-dark", GradientTo = "neutral" });
        Assert.Equal("neutral-dark", own.GradientFrom);
        Assert.Equal("neutral", own.GradientTo);
        Assert.Null(own.GradientAngle);
    }

    [Fact]
    public void TheBase_DoesNotInheritFromItself()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["sectionBasePadding"] = "spacious",
        });

        RecipeSectionStyle @base = Assert.Single(SectionStyleCatalog.Resolved(recipe.Sections));
        Assert.Equal(BaseId, @base.Id);
        Assert.Equal("spacious", @base.Padding);
    }

    // ------------------------------------------------------------------ what the site renders

    [Fact]
    public void TheBase_EmitsItsOwnRuleBlock()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["sectionBasePadding"] = "spacious",
            ["sectionBaseRadius"] = "large",
        });

        string css = SectionStyleCatalog.Css(recipe.Sections);

        Assert.Contains(SectionStyleCatalog.ClassFor(BaseId), css, StringComparison.Ordinal);
        Assert.Contains("border-radius", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ANamedStyle_RendersTheInheritedValues()
    {
        ThemeRecipe recipe = new()
        {
            Sections = new RecipeSections
            {
                NextId = 2,
                Styles =
                [
                    new RecipeSectionStyle { Id = BaseId, Name = SectionStyleCatalog.DefaultName, Radius = "large" },
                    new RecipeSectionStyle { Id = StyleRegistry.SectionId(1), Name = "Quote", Scheme = "neutral-dark" },
                ],
            },
        };

        string css = SectionStyleCatalog.Css(recipe.Sections);
        int named = css.IndexOf(SectionStyleCatalog.ClassFor(StyleRegistry.SectionId(1)), StringComparison.Ordinal);

        Assert.True(named >= 0);
        // The named style's own block carries the radius it inherited, not only the base's block.
        Assert.Contains("border-radius", css[named..], StringComparison.Ordinal);
    }

    [Fact]
    public void PickingTheBase_AppliesItsClasses()
    {
        ThemeRecipe recipe = Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["sectionBaseScheme"] = "neutral-dark",
        });

        ActiveSectionStyles active = new();
        active.Set(recipe.Sections);

        IReadOnlyList<string> classes = active.ClassesFor(BaseId);

        Assert.Contains(SectionStyleCatalog.ClassFor(BaseId), classes);
        Assert.Contains("umbfy-scheme--neutral-dark", classes);
    }

    [Fact]
    public void AStyleTheThemeDoesNotDefine_StillRendersNothing()
    {
        ActiveSectionStyles active = new();
        active.Set(Project(new Dictionary<string, string?>(StringComparer.Ordinal)).Sections);

        Assert.Empty(active.ClassesFor("umbfy-s99"));
        Assert.Empty(active.ClassesFor(null));
        Assert.Empty(active.ClassesFor("  "));
    }

    [Fact]
    public void TheCss_IsDeterministic()
    {
        ThemeRecipe recipe = WithNamedStyle(new RecipeSectionStyle
        {
            Id = StyleRegistry.SectionId(1),
            Name = "Quote",
            Padding = "compact",
        });

        Assert.Equal(SectionStyleCatalog.Css(recipe.Sections), SectionStyleCatalog.Css(recipe.Sections));
    }
}
