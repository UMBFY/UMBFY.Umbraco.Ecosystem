using System.Text.Json;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: the Headings tab. Its styles are the theme's typography rows, one per role, each now with its own weight
/// and colour; the Base heading is the theme's heading settings, kept in Advanced.
/// </summary>
public sealed class HeadingStyleLibraryTests
{
    private static string Rows(string role, params (string Alias, string Json)[] fields)
    {
        string values = string.Join(
            ",",
            fields.Prepend((SiteBuilderAliases.TypeRoleName, JsonSerializer.Serialize(role))).Select(f =>
                $$"""{"editorAlias":null,"culture":null,"segment":null,"alias":"{{f.Item1}}","value":{{f.Item2}}}"""));
        const string key = "a1000001-0009-4000-8000-0000000000aa";
        return $$"""{"layout":{"Umbraco.BlockList":[{"contentKey":"{{key}}"}]},"contentData":[{"key":"{{key}}","contentTypeKey":"{{SiteBuilderAliases.ThemeTypographyRoleKey:D}}","values":[{{values}}]}],"settingsData":[],"expose":[]}""";
    }

    private static RecipeTypeRole Project(string rows) =>
        Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<RecipeTypeRole>>(
            ThemeRecipeProjection.Project(new Dictionary<string, string?> { [SiteBuilderAliases.ThemeTypography] = rows }, null).Type.Roles));

    [Fact]
    public void The_library_offers_a_card_per_role_and_covers_the_base_heading_fields()
    {
        StyleLibrary library = StyleLibraries.Headings;
        Assert.Contains(library, StyleLibraries.All);
        Assert.Equal(NativeThemeProperties.HeadingsTab, library.Tab);
        Assert.Equal(TypographyRoles.Ids, library.Roles!.Select(r => r.Id));

        string[] baseFields = NativeThemeProperties.All
            .Where(p => p.Group == library.ValuesGroup && p.Kind != NativeThemeValueKind.Collection)
            .Select(p => p.Alias)
            .Order()
            .ToArray();
        Assert.Equal(5, baseFields.Length);
        Assert.Equal(baseFields, library.Fields.Where(f => f.BaseAlias is not null).Select(f => f.BaseAlias!).Order());

        using JsonDocument config = JsonDocument.Parse(library.ToConfigJson());
        Assert.Equal("headings", config.RootElement.GetProperty("kind").GetString());
        Assert.Equal(TypographyRoles.Ids.Count, config.RootElement.GetProperty("roles").GetArrayLength());
        Assert.Equal("h2", config.RootElement.GetProperty("roles")[3].GetProperty("id").GetString());
    }

    [Fact]
    public void Every_field_a_role_row_writes_is_in_the_library()
    {
        var row = new RecipeTypeRole
        {
            Role = "h2", FontId = "umbfy-font-x", LineHeight = 120, LetterSpacing = 1, Transform = "uppercase", Weight = 800,
            Color = "primary", SizeMobile = 28, SizeTablet = 32, SizeDesktop = 40, SizeWide = 44,
        };
        using JsonDocument written = JsonDocument.Parse(NativeStyleCollections.Typography(new RecipeType { Roles = [row] })!);
        string[] aliases = written.RootElement.GetProperty("contentData")[0].GetProperty("values").EnumerateArray()
            .Select(v => v.GetProperty("alias").GetString()!)
            .Where(a => a != SiteBuilderAliases.TypeRoleName)
            .Order()
            .ToArray();

        Assert.Equal(aliases, StyleLibraries.Headings.Fields.Where(f => f.NamedAlias is not null).Select(f => f.NamedAlias!).Order());
    }

    [Fact]
    public void A_role_keeps_its_weight_and_colour_through_the_collection_including_a_choice_stored_as_an_array()
    {
        RecipeTypeRole role = Project(Rows(
            "h2",
            (SiteBuilderAliases.TypeRoleWeight, "[\"800\"]"),
            (SiteBuilderAliases.TypeRoleColor, "\"#2563EB\"")));

        Assert.Equal(800, role.Weight);
        Assert.Equal("#2563eb", role.Color);
        Assert.Null(Project(Rows(
            "h3",
            (SiteBuilderAliases.TypeRoleWeight, "[]"),
            (SiteBuilderAliases.TypeRoleSizeDesktop, "\"30\""))).Weight);
    }

    [Fact]
    public void A_dropdown_pick_stored_as_json_text_inside_the_block_is_read_as_the_pick()
    {
        // Exactly as Umbraco stores the row: each dropdown's pick is the JSON text of a one-item array.
        string rows = Rows("h2", (SiteBuilderAliases.TypeRoleWeight, "\"[\\\"800\\\"]\""), (SiteBuilderAliases.TypeRoleTransform, "\"[\\\"uppercase\\\"]\""))
            .Replace("\"value\":\"h2\"", "\"value\":\"[\\\"h2\\\"]\"", StringComparison.Ordinal);

        RecipeTypeRole role = Project(rows);
        Assert.Equal("h2", role.Role);
        Assert.Equal(800, role.Weight);
        Assert.Equal("uppercase", role.Transform);
    }

    [Fact]
    public void Weight_rounds_to_a_hundred_and_an_unknown_colour_is_dropped()
    {
        RecipeTypeRole role = new RecipeTypeRole { Role = "h1", Weight = 650, Color = "url(x)" }.Normalize()!;
        Assert.Equal(700, role.Weight);
        Assert.Null(role.Color);
        Assert.Equal(900, new RecipeTypeRole { Role = "h1", Weight = 1200 }.Normalize()!.Weight);
    }

    [Fact]
    public void A_role_writes_its_weight_and_colour_for_the_site_stylesheet()
    {
        string css = TypographyRoleCss.Css(
            [new RecipeTypeRole { Role = "h2", Weight = 800, Color = "color.brand.primary", LetterSpacing = 1.5m }.Normalize()!],
            "t1",
            BreakpointSettings.NeutralDefaults);

        Assert.Contains("--umbfy-type-h2-weight:800;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h2-color:var(--umbfy-color-brand-primary);", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h2-tracking:1.5px;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_section_style_with_its_own_text_colour_resets_the_heading_colours()
    {
        string css = SectionStyleCatalog.Css(new RecipeSections
        {
            NextId = 2,
            Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Dark band", HeadingColor = "#ffffff" }],
        }.Normalize());

        Assert.All(TypographyRoles.HeadingIds, id => Assert.Contains("--umbfy-type-" + id + "-color:initial;", css, StringComparison.Ordinal));
        Assert.DoesNotContain("-color:initial;", SectionStyleCatalog.Css(new RecipeSections
        {
            NextId = 2,
            Styles = [new RecipeSectionStyle { Id = "umbfy-s1", Name = "Plain", Scheme = "dark" }],
        }.Normalize()), StringComparison.Ordinal);
    }

    [Fact]
    public void The_site_stylesheet_reads_each_heading_colour_and_bands_reset_it()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        for (int level = 1; level <= 6; level++)
        {
            Assert.Contains($"color: var(--umbfy-type-h{level}-color, var(--umbfy-color-text-heading", css, StringComparison.Ordinal);
            Assert.Contains($"text-transform: var(--umbfy-type-h{level}-text-transform,", css, StringComparison.Ordinal);
            Assert.Contains($"letter-spacing: var(--umbfy-type-h{level}-tracking, var(--umbfy-heading-letter-spacing", css, StringComparison.Ordinal);
        }

        Assert.Contains(":is(.umbfy-scheme, .umbfy-on-dark, .umbfy-has-bg-image, .umbfy-hero--has-video) {", css, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "CLAUDE.md")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
