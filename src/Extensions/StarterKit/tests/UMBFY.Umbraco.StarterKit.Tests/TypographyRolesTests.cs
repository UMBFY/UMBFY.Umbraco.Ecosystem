using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #434: per-role typography — a native collection where each row names one role the site stylesheet
/// already reads and overrides only the fields it fills in, including a size per breakpoint. The row's
/// identity is the role, so the same role can never be set twice over.
/// </summary>
public sealed class TypographyRolesTests
{
    private static string Collection(params (string Role, (string Alias, string Value)[] Fields)[] entries)
    {
        string Values(string role, (string Alias, string Value)[] fields) =>
            string.Join(
                ",",
                fields.Prepend((Alias: SiteBuilderAliases.TypeRoleName, Value: role)).Select(f =>
                    $$"""{"editorAlias":null,"culture":null,"segment":null,"alias":"{{f.Alias}}","value":{{System.Text.Json.JsonSerializer.Serialize(f.Value)}}}"""));

        Guid KeyOf(int index) =>
            Guid.Parse(FormattableString.Invariant($"a1000001-0009-4000-8000-{index:x12}"));

        string content = string.Join(
            ",",
            entries.Select((e, i) =>
                $$"""{"key":"{{KeyOf(i):D}}","contentTypeKey":"{{SiteBuilderAliases.ThemeTypographyRoleKey:D}}","values":[{{Values(e.Role, e.Fields)}}]}"""));

        string layout = string.Join(",", entries.Select((_, i) => $$"""{"contentKey":"{{KeyOf(i):D}}"}"""));
        return $$"""{"layout":{"Umbraco.BlockList":[{{layout}}]},"contentData":[{{content}}],"settingsData":[],"expose":[]}""";
    }

    private static ThemeRecipe Project(string? rows, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { [SiteBuilderAliases.ThemeTypography] = rows },
            previous);

    private static RecipeTypeRole Single(string? rows) =>
        Assert.Single(Assert.IsAssignableFrom<IReadOnlyList<RecipeTypeRole>>(Project(rows).Type.Roles));

    [Fact]
    public void Typography_is_a_collection_set_through_the_headings_library()
    {
        NativeThemeProperty property = NativeThemeProperties.All
            .Single(p => p.Alias == SiteBuilderAliases.ThemeTypography);

        Assert.Equal(NativeThemeValueKind.Collection, property.Kind);
        // 0.105: the Headings tab's library edits it; the collection itself is kept in Advanced.
        Assert.Equal(NativeThemeProperties.AdvancedTab, property.Tab);
        Assert.Equal("headingValues", property.Group);
        Assert.Equal("Type.Roles", property.RecipePath);
        Assert.Equal(SiteBuilderAliases.ThemeTypography, StyleLibraries.Headings.CollectionAlias);
    }

    [Fact]
    public void Every_role_is_one_the_site_stylesheet_already_reads()
    {
        Assert.All(TypographyRoles.Ids, id => Assert.Equal(id, TextStyleCatalog.RoleSuffix("type." + id)));
        Assert.Equal(TypographyRoles.Ids.Count, TypographyRoles.Ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void A_row_is_read_whole_and_clamped()
    {
        RecipeTypeRole role = Single(Collection(("h1",
        [
            (SiteBuilderAliases.TypeRoleLineHeight, "9999"),
            (SiteBuilderAliases.TypeRoleLetterSpacing, "-1.234"),
            (SiteBuilderAliases.TypeRoleTransform, "uppercase"),
            (SiteBuilderAliases.TypeRoleSizeMobile, "32"),
            (SiteBuilderAliases.TypeRoleSizeTablet, "44"),
            (SiteBuilderAliases.TypeRoleSizeDesktop, "64"),
            (SiteBuilderAliases.TypeRoleSizeWide, "9999"),
        ])));

        Assert.Equal("h1", role.Role);
        Assert.Equal(250, role.LineHeight);
        Assert.Equal(-1.23m, role.LetterSpacing);
        Assert.Equal("uppercase", role.Transform);
        Assert.Equal(32, role.SizeMobile);
        Assert.Equal(44, role.SizeTablet);
        Assert.Equal(64, role.SizeDesktop);
        Assert.Equal(240, role.SizeWide);
    }

    [Fact]
    public void A_row_may_name_a_font_from_the_library()
    {
        string fontId = StyleRegistry.FontIdFor(Guid.Parse("11111111-2222-4333-8444-555555555555"));

        RecipeTypeRole role = Single(Collection(("body",
            [(SiteBuilderAliases.TypeRoleFont, fontId)])));

        Assert.Equal(fontId, role.FontId);
    }

    [Fact]
    public void A_font_that_is_not_a_library_id_is_dropped()
    {
        Assert.Null(Project(Collection(("body",
            [(SiteBuilderAliases.TypeRoleFont, "Comic Sans")]))).Type.Roles);
    }

    [Fact]
    public void A_row_that_sets_nothing_and_an_unknown_role_are_both_dropped()
    {
        Assert.Null(Project(Collection(("body", []))).Type.Roles);
        Assert.Null(Project(Collection(("no-such-role",
            [(SiteBuilderAliases.TypeRoleSizeMobile, "20")]))).Type.Roles);
    }

    [Fact]
    public void A_role_set_twice_keeps_the_first_row()
    {
        ThemeRecipe projected = Project(Collection(
            ("h2", [(SiteBuilderAliases.TypeRoleSizeMobile, "28")]),
            ("h2", [(SiteBuilderAliases.TypeRoleSizeMobile, "40")])));

        RecipeTypeRole role = Assert.Single(projected.Type.Roles!);
        Assert.Equal(28, role.SizeMobile);
    }

    [Fact]
    public void An_absent_value_keeps_the_rows_a_theme_already_has()
    {
        ThemeRecipe previous = Project(Collection(("h3", [(SiteBuilderAliases.TypeRoleSizeMobile, "24")])));

        ThemeRecipe kept = ThemeRecipeProjection.Project(new Dictionary<string, string?>(), previous);

        Assert.Equal(24, Assert.Single(kept.Type.Roles!).SizeMobile);
    }

    [Fact]
    public void An_emptied_collection_on_a_migrated_theme_clears_the_rows()
    {
        ThemeRecipe previous = Project(Collection(("h3", [(SiteBuilderAliases.TypeRoleSizeMobile, "24")])));

        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeTypography] = string.Empty,
                ["fontHeadingId"] = "google:inter",
            },
            previous);

        Assert.Null(projected.Type.Roles);
    }

    [Fact]
    public void An_unreadable_value_keeps_the_rows()
    {
        ThemeRecipe previous = Project(Collection(("h3", [(SiteBuilderAliases.TypeRoleSizeMobile, "24")])));

        Assert.Equal(24, Assert.Single(Project("{not json", previous).Type.Roles!).SizeMobile);
    }

    [Fact]
    public void Rows_round_trip_through_the_native_collection()
    {
        ThemeRecipe projected = Project(Collection(
            ("h1", [(SiteBuilderAliases.TypeRoleSizeMobile, "32"), (SiteBuilderAliases.TypeRoleSizeDesktop, "64")]),
            ("body", [(SiteBuilderAliases.TypeRoleLineHeight, "160")])));

        string? written = NativeStyleCollections.Typography(projected.Type);
        Assert.NotNull(written);

        IReadOnlyList<RecipeTypeRole> again = Project(written).Type.Roles!;

        Assert.Equal(["h1", "body"], again.Select(r => r.Role));
        Assert.Equal(32, again[0].SizeMobile);
        Assert.Equal(64, again[0].SizeDesktop);
        Assert.Equal(160, again[1].LineHeight);
    }

    [Fact]
    public void A_size_per_screen_becomes_a_base_rule_and_one_media_query_each()
    {
        ThemeRecipe projected = Project(Collection(("h1",
        [
            (SiteBuilderAliases.TypeRoleSizeMobile, "32"),
            (SiteBuilderAliases.TypeRoleSizeDesktop, "64"),
            (SiteBuilderAliases.TypeRoleLineHeight, "110"),
            (SiteBuilderAliases.TypeRoleTransform, "uppercase"),
        ])));

        string css = ThemeRecipeBuilder.Build(projected, "umbfy-theme-1", "Test").ExtraCss;

        Assert.Contains("--umbfy-type-h1-size:32px;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h1-line-height:1.1;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h1-text-transform:uppercase;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-type-h1-size:64px;}}", css, StringComparison.Ordinal);

        // Nothing is written for a screen no row touches.
        Assert.Single(
            css.Split("@media (min-width:").Skip(1),
            block => block.Contains("--umbfy-type-h1-size", StringComparison.Ordinal));
    }

    [Fact]
    public void A_rows_font_points_at_the_library_variable()
    {
        string fontId = StyleRegistry.FontIdFor(Guid.Parse("11111111-2222-4333-8444-555555555555"));

        string css = ThemeRecipeBuilder.Build(
                Project(Collection(("body", [(SiteBuilderAliases.TypeRoleFont, fontId)]))),
                "umbfy-theme-1",
                "Test")
            .ExtraCss;

        Assert.Contains("--umbfy-type-body-font-family:var(--" + fontId + ");", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_theme_with_no_rows_writes_no_typography_css()
    {
        string css = ThemeRecipeBuilder.Build(new ThemeRecipe(), "umbfy-theme-1", "Test").ExtraCss;

        Assert.DoesNotContain("--umbfy-type-h1-size", css, StringComparison.Ordinal);
    }
}
