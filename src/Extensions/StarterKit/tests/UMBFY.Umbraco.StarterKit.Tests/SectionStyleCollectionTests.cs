using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// THEME-R05 / ADR-0020: the Section Style registry is edited as a native Block List on the Sections tab, and
/// each entry's own key is its style id, so a style keeps its identity through renames and reordering.
/// </summary>
public sealed class SectionStyleCollectionTests
{
    private static readonly Guid FirstKey = Guid.Parse("11111111-2222-4333-8444-555555555551");
    private static readonly Guid SecondKey = Guid.Parse("11111111-2222-4333-8444-555555555552");

    private static string Blocks(params string[] entries) =>
        $$"""{"layout":{"Umbraco.BlockList":[]},"contentData":[{{string.Join(',', entries)}}],"settingsData":[]}""";

    private static string Entry(Guid key, params (string Alias, string Value)[] fields)
    {
        string values = string.Join(
            ',',
            fields.Select(f => $$"""{"editorAlias":"Umbraco.TextBox","culture":null,"segment":null,"alias":"{{f.Alias}}","value":"{{f.Value}}"}"""));

        return $$"""{"key":"{{key}}","contentTypeKey":"a1000001-0008-4000-8000-0000000000c0","values":[{{values}}]}""";
    }

    private static RecipeSections? Project(string? blockValue, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(
            blockValue is null
                ? new Dictionary<string, string?>()
                : new Dictionary<string, string?> { [SiteBuilderAliases.ThemeSectionStyles] = blockValue },
            previous).Sections;

    // ------------------------------------------------------------------ ids

    [Fact]
    public void A_style_id_is_derived_from_the_entry_key()
    {
        string id = StyleRegistry.SectionIdFor(FirstKey);

        Assert.Equal("umbfy-s" + FirstKey.ToString("N"), id);
        Assert.True(StyleRegistry.IsSectionId(id));
        Assert.NotEqual(StyleRegistry.SectionIdFor(SecondKey), id);
    }

    [Theory]
    [InlineData("umbfy-s11111111222243338444555555555551", true)]
    [InlineData("umbfy-s1", true)]
    [InlineData("umbfy-section-default", true)]
    [InlineData("umbfy-S11111111222243338444555555555551", false)]
    [InlineData("umbfy-s1111111122224333844455555555555", false)]
    [InlineData("umbfy-s111111112222433384445555555555511", false)]
    public void IsSectionId_accepts_the_base_the_key_form_and_the_sequential_form(string id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsSectionId(id));

    // ------------------------------------------------------------------ projection

    [Fact]
    public void Entries_project_in_order_with_their_fields()
    {
        RecipeSections sections = Assert.IsType<RecipeSections>(Project(Blocks(
            Entry(
                FirstKey,
                ("styleName", "Dark band"),
                ("styleScheme", "dark"),
                ("stylePadding", "spacious"),
                ("styleBorder", "thin"),
                ("styleRadius", "large"),
                ("styleShadow", "medium"),
                ("styleAlign", "center")),
            Entry(SecondKey, ("styleName", "Plain")))));

        Assert.Collection(
            sections.Styles!,
            first =>
            {
                Assert.Equal(StyleRegistry.SectionIdFor(FirstKey), first.Id);
                Assert.Equal("Dark band", first.Name);
                Assert.Equal("dark", first.Scheme);
                Assert.Equal("spacious", first.Padding);
                Assert.Equal("thin", first.Border);
                Assert.Equal("large", first.Radius);
                Assert.Equal("medium", first.Shadow);
                Assert.Equal("center", first.Align);
            },
            second =>
            {
                Assert.Equal(StyleRegistry.SectionIdFor(SecondKey), second.Id);
                Assert.Equal("Plain", second.Name);
                Assert.Null(second.Scheme);
                Assert.Null(second.Padding);
            });
    }

    [Fact]
    public void An_entry_keeps_its_id_when_it_is_renamed_or_moved()
    {
        RecipeSections before = Assert.IsType<RecipeSections>(Project(Blocks(
            Entry(FirstKey, ("styleName", "Dark band")),
            Entry(SecondKey, ("styleName", "Plain")))));

        RecipeSections after = Assert.IsType<RecipeSections>(Project(Blocks(
            Entry(SecondKey, ("styleName", "Plain")),
            Entry(FirstKey, ("styleName", "Midnight band")))));

        Assert.Equal(
            before.Styles!.Select(s => s.Id).OrderBy(s => s, StringComparer.Ordinal),
            after.Styles!.Select(s => s.Id).OrderBy(s => s, StringComparer.Ordinal));
        Assert.Equal("Midnight band", Assert.Single(after.Styles!, s => s.Id == StyleRegistry.SectionIdFor(FirstKey)).Name);
    }

    [Fact]
    public void An_entry_without_a_usable_key_is_dropped()
    {
        RecipeSections? sections = Project(
            """{"contentData":[{"key":"not-a-guid","values":[{"alias":"styleName","value":"Broken"}]}]}""");

        Assert.Null(sections);
    }

    [Fact]
    public void An_empty_collection_clears_the_registry()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Old", Padding = "extra" }] },
        }.Normalize();

        Assert.Null(Project("""{"contentData":[]}""", previous));
    }

    [Fact]
    public void An_unset_property_keeps_the_stored_registry()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Old", Padding = "extra" }] },
        }.Normalize();

        Assert.Equal("extra", Assert.Single(Project(null, previous)!.Styles!).Padding);
        Assert.Equal("extra", Assert.Single(Project("   ", previous)!.Styles!).Padding);
    }

    [Fact]
    public void Unreadable_block_JSON_keeps_the_stored_registry()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Old" }] },
        }.Normalize();

        Assert.Equal("umbfy-s1", Assert.Single(Project("{ not json", previous)!.Styles!).Id);
        Assert.Equal("umbfy-s1", Assert.Single(Project("\"a string\"", previous)!.Styles!).Id);
    }

    [Fact]
    public void A_projected_style_compiles_to_CSS_under_its_key_derived_class()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeSectionStyles] = Blocks(Entry(FirstKey, ("styleName", "Dark band"), ("stylePadding", "extra"))),
            },
            previous: null);

        string css = ThemeRecipeBuilder.Build(recipe, "umbfy.design.collection", "Collection").ExtraCss;

        Assert.Contains(".umbfy-section-style--" + StyleRegistry.SectionIdFor(FirstKey) + "{", css);
        Assert.Contains("--umbfy-section-space:var(--umbfy-space-32, 8rem);", css);
    }

    [Fact]
    public void A_projection_round_trips_through_the_stored_snapshot()
    {
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeSectionStyles] = Blocks(Entry(FirstKey, ("styleName", "Dark band"), ("styleScheme", "dark"))),
            },
            previous: null);

        ThemeRecipe parsed = Assert.IsType<ThemeRecipe>(ThemeRecipe.Parse(projected.ToJson()));

        Assert.Equal(projected.ToJson(), parsed.ToJson());
        Assert.Equal("dark", Assert.Single(parsed.Sections!.Styles!).Scheme);
    }

    // ------------------------------------------------------------------ schema

    [Fact]
    public void The_collection_is_a_native_property_in_Advanced_edited_through_the_Sections_library()
    {
        // 0.105: the Sections tab shows the style library; the collection it edits sits in Advanced.
        NativeThemeProperty property = Assert.Single(
            NativeThemeProperties.All,
            p => p.Alias == SiteBuilderAliases.ThemeSectionStyles);

        Assert.Equal(NativeThemeValueKind.Collection, property.Kind);
        Assert.Equal(NativeThemeProperties.AdvancedTab, property.Tab);
        Assert.Equal("sectionValues", property.Group);
        Assert.Equal(StyleLibraries.Sections.CollectionAlias, property.Alias);
        Assert.Equal("Sections", property.RecipePath);
        Assert.Null(property.ChoiceSetId);
    }

    [Fact]
    public void The_sections_tab_sits_between_buttons_and_effects()
    {
        int Order(string alias) => NativeThemeProperties.Tabs.Single(t => t.Alias == alias).SortOrder;

        Assert.InRange(
            Order(NativeThemeProperties.SectionsTab),
            Order(NativeThemeProperties.ButtonsTab) + 1,
            Order(NativeThemeProperties.EffectsTab) - 1);
    }

    [Fact]
    public void The_declared_tab_order_is_what_the_installer_reconciles_to()
    {
        IReadOnlyList<NativeThemeTab> tabs = NativeThemeProperties.Tabs;

        // Distinct, ascending in declaration order: the installer writes these values onto the Theme's property
        // groups, so a tab added after an earlier release still lands in its declared place on an upgrade.
        Assert.Equal(tabs.Count, tabs.Select(t => t.SortOrder).Distinct().Count());
        Assert.Equal(tabs.Select(t => t.SortOrder), tabs.Select(t => t.SortOrder).Order());
        Assert.Equal(tabs.Count, tabs.Select(t => t.Alias).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void The_element_fields_offer_exactly_what_the_model_accepts()
    {
        void Same(string setId, params string[] accepted) =>
            Assert.Equal(accepted, ThemeChoiceSets.ById(setId).Values);

        Same("section-style-padding", "none", "compact", "comfortable", "spacious", "extra");
        Same("section-style-corners", "square", "small", "rounded", "large");
        Same("section-style-shadow", "none", "soft", "medium", "strong");
        Same("border-width", "none", "thin", "medium", "thick");
        Same("align", "start", "center", "end");
        Assert.Equal(ColorSchemes.BuiltIn.Select(s => s.Id), ThemeChoiceSets.ById("section-style-scheme").Values);

        // Nothing a field offers may be discarded by the model's own normalisation.
        foreach (string padding in ThemeChoiceSets.ById("section-style-padding").Values)
        {
            Assert.Equal(padding, new RecipeSectionStyle { Id = "umbfy-s1", Padding = padding }.NormalizeFields().Padding);
        }

        foreach (string scheme in ThemeChoiceSets.ById("section-style-scheme").Values)
        {
            Assert.Equal(scheme, new RecipeSectionStyle { Id = "umbfy-s1", Scheme = scheme }.NormalizeFields().Scheme);
        }
    }
}
