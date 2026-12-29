using UMBFY.Umbraco.StarterKit.Composers;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using System.Reflection;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// ADR-0020, editing surface: the dropdowns an editor sees on the Theme tabs offer exactly what the recipe
/// accepts, the data types behind them have fixed keys, and the upgrade backfill is additive and idempotent.
/// </summary>
public sealed class NativeThemeTabsTests
{
    [Fact]
    public void Every_choice_property_resolves_to_a_set_and_no_other_kind_does()
    {
        foreach (NativeThemeProperty property in NativeThemeProperties.All)
        {
            if (property.Kind == NativeThemeValueKind.Choice)
            {
                Assert.NotNull(property.ChoiceSetId);
                Assert.NotNull(ThemeChoiceSets.TryById(property.ChoiceSetId));
                Assert.NotEmpty(property.Allowed);
            }
            else
            {
                Assert.Null(property.ChoiceSetId);
                Assert.Empty(property.Allowed);
            }
        }
    }

    [Fact]
    public void Every_choice_set_has_a_unique_id_key_and_distinct_values()
    {
        Assert.Equal(ThemeChoiceSets.All.Count, ThemeChoiceSets.All.Select(s => s.Id).Distinct().Count());
        Assert.Equal(ThemeChoiceSets.All.Count, ThemeChoiceSets.All.Select(s => s.Key).Distinct().Count());
        Assert.Equal(ThemeChoiceSets.All.Count, ThemeChoiceSets.All.Select(s => s.Name).Distinct().Count());
        Assert.DoesNotContain(ThemeChoiceSets.ColorKey, ThemeChoiceSets.All.Select(s => s.Key));

        foreach (ThemeChoiceSet set in ThemeChoiceSets.All)
        {
            Assert.NotEqual(Guid.Empty, set.Key);
            Assert.NotEmpty(set.Values);
            Assert.Equal(set.Values.Count, set.Values.Distinct(StringComparer.Ordinal).Count());
            Assert.DoesNotContain(set.Values, v => string.IsNullOrWhiteSpace(v));
        }
    }

    /// <summary>
    /// Sets behind the fields of a native collection's element type, which are not properties of the Theme
    /// document type itself. The schema installer reads them by id, so an unused or misspelled set would throw
    /// at install time; this list is what keeps the coverage test honest about them.
    /// </summary>
    private static readonly string[] ElementChoiceSets =
    [
        "section-style-scheme", "section-style-padding", "border-width", "section-style-corners",
        "section-style-shadow", "align",
        "button-style-base", "button-style-scheme", "button-style-size", "button-corners", "text-case",
        "text-weight", "button-style-font", "button-style-tracking", "button-style-icon-size",
        "button-style-icon-gap", "button-style-mobile-width", "button-style-hover-effect",
        // Font Library entry fields (V1 issue #434).
        "font-source", "font-style", "font-weight", "font-stack",
        // Typography row fields (V1 issue #434).
        "type-role", "type-transform",
    ];

    /// <summary>
    /// V1 issue #434: the band's button style is a theme style id, not a fixed list. A theme defines its own
    /// button styles, so the field stores a plain id and the shared Style Id Picker fills the options from the
    /// scoped design API; the drop-down it replaced is retired but its key is kept, so an install provisioned
    /// with it can be repointed rather than left behind (ADR-0011).
    /// </summary>
    [Fact]
    public void TheBandsButtonStyle_IsAStyleId_NotAFixedList()
    {
        NativeThemeProperty property = Assert.Single(
            NativeThemeProperties.All,
            p => p.Alias == SiteBuilderAliases.SectionBaseButtons);

        Assert.Equal(NativeThemeValueKind.StyleId, property.Kind);
        Assert.Null(property.ChoiceSetId);
        Assert.Empty(property.Allowed);
        Assert.Equal("Sections.Base.Buttons", property.RecipePath);

        Assert.DoesNotContain(ThemeChoiceSets.All, s => s.Id == "section-style-buttons");
        Assert.DoesNotContain(ThemeChoiceSets.RetiredSectionButtonsDropdownKey, ThemeChoiceSets.All.Select(s => s.Key));
        Assert.NotEqual(ThemeChoiceSets.ButtonStylePickerKey, ThemeChoiceSets.RetiredSectionButtonsDropdownKey);
        Assert.Equal("Umbraco.Plain.String", ThemeChoiceSets.StylePickerEditorAlias);
    }

    [Fact]
    public void Every_set_is_used_by_at_least_one_property_or_collection_field()
    {
        HashSet<string> used = NativeThemeProperties.All
            .Where(p => p.ChoiceSetId is not null)
            .Select(p => p.ChoiceSetId!)
            .ToHashSet(StringComparer.Ordinal);

        foreach (string set in ElementChoiceSets)
        {
            Assert.NotNull(ThemeChoiceSets.TryById(set));
            used.Add(set);
        }

        Assert.DoesNotContain(ThemeChoiceSets.All, set => !used.Contains(set.Id));
    }

    /// <summary>
    /// The guarantee that matters to an editor: nothing offered in a dropdown is discarded by the recipe's own
    /// normalisation, so a picked value survives save → compile → reopen.
    /// </summary>
    [Fact]
    public void Every_offered_value_survives_the_projection()
    {
        foreach (NativeThemeProperty property in
                 NativeThemeProperties.All.Where(p => p.Kind == NativeThemeValueKind.Choice))
        {
            foreach (string value in property.Allowed)
            {
                Dictionary<string, string?> values = new(StringComparer.Ordinal) { [property.Alias] = value };

                // A gradient is one value in two fields: a single end is not a gradient, and the recipe drops it
                // on purpose (RecipeSectionStyle.NormalizeFields). Offer the pair so the field is really tested.
                foreach (string partner in GradientPartners(property.Alias))
                {
                    values[partner] = value;
                }

                ThemeRecipe projected = ThemeRecipeProjection.Project(values, null);

                Assert.Equal(
                    value,
                    ThemeRecipeProjection.Flatten(projected)[property.Alias]);
            }
        }
    }

    /// <summary>The other end of a gradient pair, for an alias that is one end of one.</summary>
    private static IEnumerable<string> GradientPartners(string alias) => alias switch
    {
        SiteBuilderAliases.SectionBaseGradientFrom => [SiteBuilderAliases.SectionBaseGradientTo],
        SiteBuilderAliases.SectionBaseGradientTo => [SiteBuilderAliases.SectionBaseGradientFrom],
        _ => [],
    };

    /// <summary>
    /// The installer orders the Theme type's tabs by the first appearance of their alias, so the catalogue has to
    /// be ordered by the declared tab order. Found on a real host: the Advanced tab (the read-only snapshot) came
    /// out first, before General.
    /// </summary>
    [Fact]
    public void The_catalogue_is_ordered_by_the_declared_tab_order()
    {
        Dictionary<string, int> order = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.SortOrder, StringComparer.Ordinal);

        List<string> firstAppearance = [];
        foreach (NativeThemeProperty property in NativeThemeProperties.All)
        {
            if (!firstAppearance.Contains(property.Tab, StringComparer.Ordinal))
            {
                firstAppearance.Add(property.Tab);
            }
        }

        Assert.Equal(firstAppearance.OrderBy(a => order[a]).ToArray(), firstAppearance.ToArray());
        Assert.Equal(NativeThemeProperties.AdvancedTab, NativeThemeProperties.Tabs.MaxBy(t => t.SortOrder)!.Alias);
    }

    [Fact]
    public void Every_property_declares_a_group_and_a_label()
    {
        foreach (NativeThemeProperty property in NativeThemeProperties.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(property.Group));
            Assert.False(string.IsNullOrWhiteSpace(property.Label));
            Assert.False(string.IsNullOrWhiteSpace(property.Description));
        }
    }

    /// <summary>
    /// The projection and the backfill read and write invariant values. Nothing in the Starter Kit schema makes a
    /// type culture-variant; this holds that true, because a variant Theme would need per-culture reads.
    /// </summary>
    [Fact]
    public void The_schema_installer_never_makes_a_type_culture_variant()
    {
        string schema = Path.Combine(
            Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema");

        // ADR-0023: the opt-in step for the website's pages is the one exception; MultilingualTests pins that it
        // never names the Theme or any element type.
        foreach (string file in Directory.GetFiles(schema, "*.cs", SearchOption.AllDirectories)
                     .Where(f => Path.GetFileName(f) != MultilingualTests.CultureVariationSource))
        {
            string source = File.ReadAllText(file);
            Assert.DoesNotContain("VariesByCulture", source, StringComparison.Ordinal);
            Assert.DoesNotContain("ContentVariation.Culture", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void The_backfill_fills_only_empty_declared_properties()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["colorPrimary"] = "#abcdef",
                ["fontHeadingId"] = "system:serif",
                ["fontBodyId"] = "system:geometric",
            },
            null);

        IReadOnlyDictionary<string, string?> stored = ThemeRecipeProjection.Flatten(recipe);
        Assert.Equal("system:serif", stored["fontHeadingId"]);

        // Heading font already set by an editor, body font blank, primary colour not declared on this type.
        Dictionary<string, string?> current = new()
        {
            ["fontHeadingId"] = "editor-choice",
            ["fontBodyId"] = "   ",
        };

        IReadOnlyDictionary<string, string?> writes = NativeThemeBackfill.Plan(
            recipe,
            alias => current.GetValueOrDefault(alias),
            current.ContainsKey);

        Assert.Equal("system:geometric", Assert.Contains("fontBodyId", writes));
        Assert.DoesNotContain("fontHeadingId", writes);
        Assert.DoesNotContain("colorPrimary", writes);
    }

    [Fact]
    public void The_backfill_is_idempotent()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { ["fontBodyId"] = "system:geometric" },
            null);

        Dictionary<string, string?> current = NativeThemeProperties.Aliases
            .ToDictionary(alias => alias, _ => (string?)null);

        IReadOnlyDictionary<string, string?> first = NativeThemeBackfill.Plan(
            recipe, alias => current.GetValueOrDefault(alias), current.ContainsKey);

        Assert.NotEmpty(first);
        foreach ((string alias, string? value) in first)
        {
            current[alias] = value;
        }

        IReadOnlyDictionary<string, string?> second = NativeThemeBackfill.Plan(
            recipe, alias => current.GetValueOrDefault(alias), current.ContainsKey);

        Assert.Empty(second);
    }

    /// <summary>
    /// The reset an upgrade used to cause: the backfill's stamp was fixed, so once it had run a release that
    /// added a native property never filled that one in. The theme already held native values, so the
    /// projection read the new property's emptiness as a deliberate clear and wrote the package default over
    /// what the stored design said, and that part of the design was lost on the theme's next save. The stamp
    /// now carries the alias set, so adding a property makes the backfill run again.
    /// </summary>
    [Fact]
    public void AddingANativeProperty_MakesTheBackfillRunAgain()
    {
        string before = StarterKitSchemaStartupHandler.AliasDigest(["colorPrimary", "fontHeadingId"]);
        string after = StarterKitSchemaStartupHandler.AliasDigest(["colorPrimary", "fontHeadingId", "sectionPadding"]);

        Assert.NotEqual(before, after);
        Assert.Equal(before, StarterKitSchemaStartupHandler.AliasDigest(["fontHeadingId", "colorPrimary"]));
        Assert.Equal(
            "v1-complete-" + StarterKitSchemaStartupHandler.AliasDigest(NativeThemeProperties.Aliases),
            StarterKitSchemaStartupHandler.NativeThemeComplete);
    }

    /// <summary>
    /// What the fixed stamp cost: a property added after the backfill had run stayed empty, and the projection
    /// then replaced the stored recipe's value with the package default. The backfill's own plan still fills
    /// such a property from the recipe, which is what re-running it restores.
    /// </summary>
    [Fact]
    public void AnEmptyPropertyOnAnAdoptedTheme_LosesTheStoredDesign_UntilTheBackfillFillsIt()
    {
        ThemeRecipe stored = new() { Colors = new RecipeColors { Primary = "#123456" }, Type = new RecipeType { Scale = "dramatic" } };

        // The upgraded theme: one native property filled (so the theme counts as adopted), the newly added
        // typeScale still empty.
        Dictionary<string, string?> native = new(StringComparer.Ordinal)
        {
            ["colorPrimary"] = "#123456",
            ["typeScale"] = string.Empty,
        };

        ThemeRecipe projected = ThemeRecipeProjection.Project(native, stored);
        Assert.NotEqual("dramatic", projected.Type?.Scale);

        IReadOnlyDictionary<string, string?> plan = NativeThemeBackfill.Plan(
            stored, alias => native.GetValueOrDefault(alias), native.ContainsKey);
        Assert.Equal("""["dramatic"]""", plan["typeScale"]);

        foreach ((string alias, string? value) in plan)
        {
            native[alias] = value;
        }

        Assert.Equal("dramatic", ThemeRecipeProjection.Project(native, stored).Type?.Scale);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }
}
