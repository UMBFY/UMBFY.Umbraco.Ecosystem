using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #432: a theme stored before the native style collections existed keeps its named styles in the
/// recipe. The upgrade adds the collections empty, and because the node's scalars make it count as migrated, an
/// empty collection reads as "the editor deleted every style" — so the registry has to be written into the
/// collection, under keys that keep each style's id, before that reading becomes true.
/// </summary>
public sealed class LegacyStyleMigrationTests
{
    private static ThemeRecipe LegacyRecipe() => new ThemeRecipe
    {
        Sections = new RecipeSections
        {
            NextId = 3,
            Styles =
            [
                new RecipeSectionStyle
                {
                    Id = StyleRegistry.SectionId(1),
                    Name = "Dark band",
                    Scheme = "neutral-dark",
                    Padding = "spacious",
                    Align = "center",
                },
                new RecipeSectionStyle
                {
                    Id = StyleRegistry.SectionId(2),
                    Name = "Brand gradient",
                    GradientFrom = "brand",
                    GradientTo = "accent",
                    GradientAngle = 90,
                },
            ],
        },
        Buttons = new RecipeButtons
        {
            NextId = 2,
            Styles =
            [
                new RecipeButtonStyle
                {
                    Id = StyleRegistry.ButtonId(1),
                    Name = "Call to action",
                    Base = "solid",
                    Scheme = "accent",
                    Shape = "pill",
                },
            ],
        },
    }.Normalize();

    private static IReadOnlyDictionary<string, string?> Plan(ThemeRecipe recipe, Dictionary<string, string?> stored) =>
        NativeThemeBackfill.Plan(
            recipe,
            alias => stored.GetValueOrDefault(alias),
            stored.ContainsKey);

    /// <summary>The node as an upgrade leaves it: every native property declared, all of them empty.</summary>
    private static Dictionary<string, string?> UpgradedNode()
    {
        Dictionary<string, string?> node = NativeThemeProperties.Aliases
            .ToDictionary(a => a, _ => (string?)null, StringComparer.Ordinal);
        node[SiteBuilderAliases.ThemeSectionStyles] = null;
        node[SiteBuilderAliases.ThemeButtonStyles] = null;
        return node;
    }

    [Fact]
    public void The_upgrade_writes_the_stored_registries_into_the_collections()
    {
        IReadOnlyDictionary<string, string?> writes = Plan(LegacyRecipe(), UpgradedNode());

        Assert.True(writes.ContainsKey(SiteBuilderAliases.ThemeSectionStyles));
        Assert.True(writes.ContainsKey(SiteBuilderAliases.ThemeButtonStyles));
    }

    [Fact]
    public void A_migrated_style_keeps_the_id_its_pages_reference()
    {
        IReadOnlyDictionary<string, string?> writes = Plan(LegacyRecipe(), UpgradedNode());

        RecipeSections? sections = Project(writes[SiteBuilderAliases.ThemeSectionStyles], previous: null);
        Assert.NotNull(sections);
        // The permanent base is supplied by the catalogue, not stored, so the registry holds the two named styles.
        Assert.Equal(
            [StyleRegistry.SectionId(1), StyleRegistry.SectionId(2)],
            (sections!.Styles ?? []).Select(s => s.Id).Order(StringComparer.Ordinal).ToArray());

        RecipeButtons? buttons = ProjectButtons(writes[SiteBuilderAliases.ThemeButtonStyles], previous: null);
        Assert.NotNull(buttons);
        Assert.Contains(buttons!.Styles ?? [], s => s.Id == StyleRegistry.ButtonId(1));
    }

    [Fact]
    public void Every_field_the_registry_held_survives_the_round_trip()
    {
        IReadOnlyDictionary<string, string?> writes = Plan(LegacyRecipe(), UpgradedNode());
        RecipeSections sections = Project(writes[SiteBuilderAliases.ThemeSectionStyles], previous: null)!;

        RecipeSectionStyle dark = Assert.Single(sections.Styles ?? [], s => s.Id == StyleRegistry.SectionId(1));
        Assert.Equal("Dark band", dark.Name);
        Assert.Equal("neutral-dark", dark.Scheme);
        Assert.Equal("spacious", dark.Padding);
        Assert.Equal("center", dark.Align);

        // The gradient fields are why the collection gained them in v38: without them this style would come back
        // as a flat band.
        RecipeSectionStyle gradient = Assert.Single(sections.Styles ?? [], s => s.Id == StyleRegistry.SectionId(2));
        Assert.Equal("brand", gradient.GradientFrom);
        Assert.Equal("accent", gradient.GradientTo);
        Assert.Equal(90, gradient.GradientAngle);

        RecipeButtons buttons = ProjectButtons(writes[SiteBuilderAliases.ThemeButtonStyles], previous: null)!;
        RecipeButtonStyle cta = Assert.Single(buttons.Styles ?? [], s => s.Id == StyleRegistry.ButtonId(1));
        Assert.Equal("Call to action", cta.Name);
        Assert.Equal("accent", cta.Scheme);
        Assert.Equal("pill", cta.Shape);
    }

    [Fact]
    public void Running_the_upgrade_twice_writes_the_collections_once()
    {
        Dictionary<string, string?> node = UpgradedNode();
        IReadOnlyDictionary<string, string?> first = Plan(LegacyRecipe(), node);

        foreach ((string alias, string? value) in first)
        {
            node[alias] = value;
        }

        IReadOnlyDictionary<string, string?> second = Plan(LegacyRecipe(), node);

        Assert.DoesNotContain(SiteBuilderAliases.ThemeSectionStyles, second.Keys);
        Assert.DoesNotContain(SiteBuilderAliases.ThemeButtonStyles, second.Keys);
    }

    [Fact]
    public void An_editor_who_empties_a_migrated_collection_still_clears_it()
    {
        // The point of the migration: once the collection holds the registry, an empty collection is a deletion
        // and is honoured as one.
        RecipeSections? cleared = Project(string.Empty, previous: LegacyRecipe().Sections, adopted: true);

        Assert.True(cleared is null || (cleared.Styles ?? []).All(s => s.Id == StyleRegistry.SectionDefaultId));
    }

    [Fact]
    public void A_theme_that_never_had_styles_gets_no_collection_written()
    {
        IReadOnlyDictionary<string, string?> writes = Plan(new ThemeRecipe().Normalize(), UpgradedNode());

        Assert.DoesNotContain(SiteBuilderAliases.ThemeSectionStyles, writes.Keys);
        Assert.DoesNotContain(SiteBuilderAliases.ThemeButtonStyles, writes.Keys);
    }

    [Fact]
    public void A_style_the_editor_already_holds_natively_is_not_rewritten()
    {
        Dictionary<string, string?> node = UpgradedNode();
        node[SiteBuilderAliases.ThemeSectionStyles] = "{\"contentData\":[]}";

        IReadOnlyDictionary<string, string?> writes = Plan(LegacyRecipe(), node);

        Assert.DoesNotContain(SiteBuilderAliases.ThemeSectionStyles, writes.Keys);
    }

    [Fact]
    public void Legacy_keys_are_fixed_so_a_second_upgrade_produces_the_same_value()
    {
        Assert.Equal(
            StyleRegistry.SectionKeyFor(StyleRegistry.SectionId(1)),
            StyleRegistry.SectionKeyFor(StyleRegistry.SectionId(1)));

        Assert.NotEqual(
            StyleRegistry.SectionKeyFor(StyleRegistry.SectionId(1)),
            StyleRegistry.SectionKeyFor(StyleRegistry.SectionId(2)));

        // A section's key must never collide with a button's, or one registry's migration would read as the other's.
        Assert.NotEqual(
            StyleRegistry.SectionKeyFor(StyleRegistry.SectionId(1)),
            StyleRegistry.ButtonKeyFor(StyleRegistry.ButtonId(1)));

        // An id already derived from a key maps back to that key, so a native style is not moved.
        Guid key = Guid.Parse("31111111-2222-4333-8444-555555555551");
        Assert.Equal(key, StyleRegistry.SectionKeyFor(StyleRegistry.SectionIdFor(key)));

        // The permanent base is supplied, not stored: it has no place in the collection.
        Assert.Null(StyleRegistry.SectionKeyFor(StyleRegistry.SectionDefaultId));
        Assert.Null(StyleRegistry.ButtonKeyFor(StyleRegistry.ButtonDefaultId));
    }

    private static RecipeSections? Project(string? blockValue, RecipeSections? previous, bool adopted = true) =>
        ProjectRecipe(SiteBuilderAliases.ThemeSectionStyles, blockValue, previous is null ? null : new ThemeRecipe { Sections = previous }, adopted).Sections;

    private static RecipeButtons? ProjectButtons(string? blockValue, RecipeButtons? previous, bool adopted = true) =>
        ProjectRecipe(SiteBuilderAliases.ThemeButtonStyles, blockValue, previous is null ? null : new ThemeRecipe { Buttons = previous }, adopted).Buttons;

    private static ThemeRecipe ProjectRecipe(string alias, string? blockValue, ThemeRecipe? previous, bool adopted)
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal) { [alias] = blockValue };
        if (adopted)
        {
            // Any native value at all is what makes an empty field read as a choice rather than an absence.
            values["basedOn"] = "corporate";
        }

        return ThemeRecipeProjection.Project(values, previous);
    }
}
