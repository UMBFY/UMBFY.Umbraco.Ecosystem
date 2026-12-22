using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #434: the theme's Font Library — a native collection of families, each in one style and weight,
/// that typography roles can point at. The entry's own key is the font's identity, so a rename or a reorder
/// never changes the face text already using it renders in.
/// </summary>
public sealed class FontLibraryTests
{
    private static readonly Guid EntryKey = Guid.Parse("11111111-2222-4333-8444-555555555555");

    private static string Collection(params (Guid Key, (string Alias, string Value)[] Fields)[] entries)
    {
        string Values((string Alias, string Value)[] fields) =>
            string.Join(
                ",",
                fields.Select(f =>
                    $$"""{"editorAlias":null,"culture":null,"segment":null,"alias":"{{f.Alias}}","value":{{System.Text.Json.JsonSerializer.Serialize(f.Value)}}}"""));

        string content = string.Join(
            ",",
            entries.Select(e =>
                $$"""{"key":"{{e.Key:D}}","contentTypeKey":"{{SiteBuilderAliases.ThemeFontKey:D}}","values":[{{Values(e.Fields)}}]}"""));

        string layout = string.Join(",", entries.Select(e => $$"""{"contentKey":"{{e.Key:D}}"}"""));
        return $$"""{"layout":{"Umbraco.BlockList":[{{layout}}]},"contentData":[{{content}}],"settingsData":[],"expose":[]}""";
    }

    private static ThemeRecipe Project(string? library, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { [SiteBuilderAliases.ThemeFonts] = library },
            previous);

    [Fact]
    public void The_library_is_a_collection_on_the_fonts_tab()
    {
        NativeThemeProperty property = NativeThemeProperties.All
            .Single(p => p.Alias == SiteBuilderAliases.ThemeFonts);

        Assert.Equal(NativeThemeValueKind.Collection, property.Kind);
        Assert.Equal(NativeThemeProperties.FontsTab, property.Tab);
        Assert.Equal("Fonts.Library", property.RecipePath);
    }

    [Fact]
    public void A_font_id_is_the_entrys_key_and_round_trips()
    {
        string id = StyleRegistry.FontIdFor(EntryKey);

        Assert.StartsWith(StyleRegistry.FontPrefix, id, StringComparison.Ordinal);
        Assert.Equal(EntryKey, StyleRegistry.FontKeyFor(id));
        Assert.Null(StyleRegistry.FontKeyFor("umbfy-btn-3"));
        Assert.Null(StyleRegistry.FontKeyFor(null));
    }

    [Fact]
    public void A_google_entry_is_read_with_its_style_and_weight()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "google"),
            (SiteBuilderAliases.FontEntryFamily, "google:lora"),
            (SiteBuilderAliases.FontEntryStyle, "italic"),
            (SiteBuilderAliases.FontEntryWeight, "700"),
            (SiteBuilderAliases.FontEntryName, "Lora bold italic"),
        ])));

        RecipeLibraryFont font = Assert.Single(projected.Fonts.Library!);
        Assert.Equal(StyleRegistry.FontIdFor(EntryKey), font.Id);
        Assert.Equal("google", font.Source);
        Assert.Equal("google:lora", font.Family);
        Assert.Equal("italic", font.Style);
        Assert.Equal(700, font.Weight);
        Assert.Equal("Lora bold italic", font.Label());
    }

    [Fact]
    public void An_entry_with_no_label_reads_as_its_family_stack_style_and_weight()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "system"),
            (SiteBuilderAliases.FontEntryFamily, "system:serif"),
            (SiteBuilderAliases.FontEntryWeight, "400"),
        ])));

        RecipeLibraryFont font = Assert.Single(projected.Fonts.Library!);
        Assert.Equal("System Serif, serif, normal, 400", font.Label());
    }

    [Fact]
    public void A_custom_entry_keeps_its_name_stack_and_files()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "custom"),
            (SiteBuilderAliases.FontEntryCustomName, "Brand Sans"),
            (SiteBuilderAliases.FontEntryCustomStack, "serif"),
            (SiteBuilderAliases.FontEntryCustomFiles,
                """[{"url":"/media/ab/brand-bold.woff2","weight":700,"style":"normal"}]"""),
        ])));

        RecipeLibraryFont font = Assert.Single(projected.Fonts.Library!);
        Assert.True(font.IsCustom);
        Assert.Equal("Brand Sans", font.CustomName);
        Assert.Equal("serif", font.CustomStack);
        Assert.Equal("/media/ab/brand-bold.woff2", Assert.Single(font.Files!).Url);
        Assert.Contains("\"Brand Sans\"", font.Stack(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_custom_entry_with_no_family_name_is_dropped()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "custom"),
            (SiteBuilderAliases.FontEntryCustomStack, "sans-serif"),
        ])));

        Assert.Null(projected.Fonts.Library);
    }

    [Fact]
    public void A_file_the_browser_cannot_load_is_dropped_from_a_library_entry()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "custom"),
            (SiteBuilderAliases.FontEntryCustomName, "Brand Sans"),
            (SiteBuilderAliases.FontEntryCustomFiles,
                """[{"url":"/media/ab/brand.ttf","weight":400,"style":"normal"}]"""),
        ])));

        RecipeLibraryFont font = Assert.Single(projected.Fonts.Library!);
        Assert.Null(font.Files);
    }

    [Fact]
    public void A_source_that_disagrees_with_the_family_follows_the_family()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "system"),
            (SiteBuilderAliases.FontEntryFamily, "google:lora"),
        ])));

        RecipeLibraryFont font = Assert.Single(projected.Fonts.Library!);
        Assert.Equal("google", font.Source);
        Assert.Equal("google:lora", font.Family);
    }

    [Fact]
    public void An_absent_library_keeps_the_one_already_stored()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
            [(SiteBuilderAliases.FontEntryFamily, "google:lora")])));

        ThemeRecipe projected = ThemeRecipeProjection.Project(new Dictionary<string, string?>(), stored);

        Assert.Equal("google:lora", Assert.Single(projected.Fonts.Library!).Family);
    }

    [Fact]
    public void An_emptied_library_on_a_migrated_theme_clears_it()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
            [(SiteBuilderAliases.FontEntryFamily, "google:lora")])));

        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeFonts] = string.Empty,
                ["fontHeadingId"] = "google:inter",
            },
            stored);

        Assert.Null(projected.Fonts.Library);
    }

    [Fact]
    public void A_library_that_will_not_parse_keeps_the_one_already_stored()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
            [(SiteBuilderAliases.FontEntryFamily, "google:lora")])));

        ThemeRecipe projected = Project("{ not json", stored);

        Assert.Equal("google:lora", Assert.Single(projected.Fonts.Library!).Family);
    }

    [Fact]
    public void The_library_round_trips_through_the_native_collection()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "custom"),
            (SiteBuilderAliases.FontEntryCustomName, "Brand Sans"),
            (SiteBuilderAliases.FontEntryCustomStack, "monospace"),
            (SiteBuilderAliases.FontEntryCustomFiles,
                """[{"url":"/media/ab/brand-bold.woff2","weight":700,"style":"normal"}]"""),
        ])));

        // The write-back is the migration direction: a theme upgraded from the snapshot has to come back
        // through the reader unchanged, or an upgrade would lose or renumber the library.
        string? written = NativeStyleCollections.Fonts(stored.Fonts);
        RecipeLibraryFont back = Assert.Single(Project(written).Fonts.Library!);

        Assert.Equal(StyleRegistry.FontIdFor(EntryKey), back.Id);
        Assert.Equal("Brand Sans", back.CustomName);
        Assert.Equal("monospace", back.CustomStack);
        Assert.Equal(700, Assert.Single(back.Files!).Weight);
    }

    [Fact]
    public void A_library_google_font_is_fetched_in_the_weight_it_asks_for()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "google"),
            (SiteBuilderAliases.FontEntryFamily, "google:lora"),
            (SiteBuilderAliases.FontEntryWeight, "900"),
        ])));

        string url = ThemeRecipeBuilder.GoogleStylesheetUrl(stored)!;

        Assert.Contains("Lora", url, StringComparison.Ordinal);
        Assert.Contains("900", url, StringComparison.Ordinal);
    }

    [Fact]
    public void A_custom_library_font_is_served_from_this_site()
    {
        ThemeRecipe stored = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntrySource, "custom"),
            (SiteBuilderAliases.FontEntryCustomName, "Brand Sans"),
            (SiteBuilderAliases.FontEntryCustomFiles,
                """[{"url":"/media/ab/brand-bold.woff2","weight":700,"style":"normal"}]"""),
        ])));

        string css = ThemeRecipeBuilder.Build(stored, "umbfy-test", "Test").ExtraCss;

        Assert.Contains("@font-face", css, StringComparison.Ordinal);
        Assert.Contains("/media/ab/brand-bold.woff2", css, StringComparison.Ordinal);
        Assert.Contains("--" + StyleRegistry.FontIdFor(EntryKey) + ":", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_entries_of_the_same_family_keep_their_own_identities()
    {
        Guid second = Guid.Parse("66666666-7777-4888-8999-aaaaaaaaaaaa");
        ThemeRecipe projected = Project(Collection(
            (EntryKey,
            [
                (SiteBuilderAliases.FontEntryFamily, "google:lora"),
                (SiteBuilderAliases.FontEntryWeight, "400"),
            ]),
            (second,
            [
                (SiteBuilderAliases.FontEntryFamily, "google:lora"),
                (SiteBuilderAliases.FontEntryWeight, "700"),
            ])));

        List<RecipeLibraryFont> library = projected.Fonts.Library!;

        Assert.Equal(2, library.Count);
        Assert.Equal([400, 700], library.Select(f => f.Weight));
        Assert.Equal(2, library.Select(f => f.Id).Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void The_weight_an_entry_stores_is_a_hundred_step_between_100_and_900()
    {
        ThemeRecipe projected = Project(Collection((EntryKey,
        [
            (SiteBuilderAliases.FontEntryFamily, "google:lora"),
            (SiteBuilderAliases.FontEntryWeight, "9999"),
        ])));

        Assert.Equal(900, Assert.Single(projected.Fonts.Library!).Weight);
    }
    /// <summary>
    /// A face described once in the Font Library can be picked for headings and body text, so an editor does
    /// not type the family, its fallback category and its files again beside every role. The id survives
    /// normalisation and the theme compiles with that face rather than the catalogue default.
    /// </summary>
    [Fact]
    public void AFontLibraryEntry_CanBeTheHeadingFont_AndSurvivesNormalisation()
    {
        RecipeLibraryFont entry = new()
        {
            Id = "umbfy-f-1",
            Name = "Brand Display",
            Source = RecipeLibraryFont.SourceGoogle,
            Family = "google:inter",
            Weight = 700,
        };

        RecipeFonts fonts = new()
        {
            Heading = new RecipeFont { Id = "umbfy-f-1" },
            Body = new RecipeFont { Id = "system:sans" },
            Library = [entry],
        };

        RecipeFonts normalized = fonts.Normalize();

        Assert.Equal("umbfy-f-1", normalized.Heading.Id);
        Assert.Equal("system:sans", normalized.Body.Id);
        Assert.Equal(entry.Resolve().Stack, ThemeRecipeBuilder.RoleFont(normalized, normalized.Heading).Stack);
    }

    /// <summary>
    /// A role naming an id the library does not hold still falls back to the catalogue, so a library entry
    /// that was deleted cannot leave a theme with no font at all.
    /// </summary>
    [Fact]
    public void ARoleNamingAMissingLibraryEntry_FallsBackToTheCatalogue()
    {
        RecipeFonts fonts = new()
        {
            Heading = new RecipeFont { Id = "umbfy-f-9" },
            Body = new RecipeFont { Id = "system:sans" },
        };

        RecipeFonts normalized = fonts.Normalize();

        Assert.NotEqual("umbfy-f-9", normalized.Heading.Id);
        Assert.False(string.IsNullOrEmpty(ThemeRecipeBuilder.RoleFont(normalized, normalized.Heading).Stack));
    }
}