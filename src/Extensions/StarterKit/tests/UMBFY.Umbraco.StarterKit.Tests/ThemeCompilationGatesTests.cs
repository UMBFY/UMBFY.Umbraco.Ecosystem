using System.Globalization;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433 acceptance gates: the same recipe always compiles to the same CSS, whatever the server's
/// culture; preview and published CSS are the same stylesheet; and a recipe stored by any shipped schema
/// version survives the native route unchanged.
/// </summary>
public sealed class ThemeCompilationGatesTests
{
    private static string Compile(ThemeRecipe recipe, string themeId = "umbfy.design.t", string themeName = "Theme")
    {
        ThemeBuildResult build = ThemeRecipeBuilder.Build(recipe, themeId, themeName);
        ThemeCssCompiler compiler = new(new CssVariableGenerator(), new CssOptimizer(), new AssetPipelineDiagnostics());

        // The same two pieces, in the same order, that UmbfyThemeAssets puts together for a page and a preview.
        return compiler.Compile(build.Effective).MinifiedCss + "\n" + build.ExtraCss;
    }

    private static ThemeRecipe Rich() => NativeThemePersistenceTests.FullyCustomised().Normalize();

    // ------------------------------------------------------------------ determinism

    [Fact]
    public void The_same_recipe_compiles_to_the_same_stylesheet()
    {
        ThemeRecipe recipe = Rich();

        string first = Compile(recipe);
        string second = Compile(recipe);

        Assert.Equal(first, second);
        Assert.NotEmpty(first);
    }

    [Fact]
    public void The_order_the_native_values_arrive_in_does_not_change_the_stylesheet()
    {
        ThemeRecipe recipe = Rich();
        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(recipe);

        Dictionary<string, string?> forwards = new(flat, StringComparer.Ordinal);
        Dictionary<string, string?> backwards = new(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string?> pair in flat.Reverse())
        {
            backwards[pair.Key] = pair.Value;
        }

        Assert.Equal(
            Compile(ThemeRecipeProjection.Project(forwards, recipe)),
            Compile(ThemeRecipeProjection.Project(backwards, recipe)));
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    [InlineData("ar-SA")]
    public void The_server_culture_does_not_change_the_stylesheet(string culture)
    {
        ThemeRecipe recipe = Rich();
        string invariant = Compile(recipe);

        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        CultureInfo previousUi = CultureInfo.CurrentUICulture;
        try
        {
            // A comma decimal separator or a Turkish dotless i in a class name would break every site on that server.
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            Assert.Equal(invariant, Compile(recipe));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUi;
        }
    }

    // ------------------------------------------------------------------ preview parity

    [Fact]
    public void A_preview_is_the_same_stylesheet_the_published_page_gets()
    {
        ThemeRecipe recipe = Rich();

        // UmbfyThemeAssets builds a preview with the name "Preview" and a page with the theme's real name.
        Assert.Equal(
            Compile(recipe, "umbfy.design.t", "Preview"),
            Compile(recipe, "umbfy.design.t", "A customer's theme name"));
    }

    [Fact]
    public void The_theme_name_never_reaches_the_stylesheet()
    {
        string css = Compile(Rich(), "umbfy.design.t", "Zzgribble");

        Assert.DoesNotContain("Zzgribble", css, StringComparison.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ migration fixtures

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(ThemeRecipe.CurrentSchemaVersion)]
    public void A_recipe_stored_by_any_shipped_schema_version_survives_the_native_route(int schemaVersion)
    {
        ThemeRecipe stored = new ThemeRecipe
        {
            SchemaVersion = schemaVersion,
            Colors = Rich().Colors,
            Fonts = Rich().Fonts,
            Type = Rich().Type,
            Shape = Rich().Shape,
            Layout = Rich().Layout,
            Spacing = Rich().Spacing,
            Motion = Rich().Motion,
            CustomCss = Rich().CustomCss,
        }.Normalize();

        // The one-time backfill: native properties written from the stored snapshot, then read back.
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(ThemeRecipeProjection.Flatten(stored), StringComparer.Ordinal),
            stored);

        Assert.Equal(ThemeRecipe.CurrentSchemaVersion, projected.SchemaVersion);
        Assert.Equal(Compile(stored.Normalize()), Compile(projected));
    }

    /// <summary>
    /// Stored JSON as each shipped schema version wrote it, not an object built from today's model: this is what
    /// catches a property that was renamed or moved since.
    /// </summary>
    [Theory]
    [InlineData(
        1,
        """
        {"schemaVersion":1,"colors":{"primary":"#2563eb","text":"#111827","background":"#ffffff"},
         "fonts":{"heading":{"family":"Inter"},"body":{"family":"Inter"}},
         "shape":{"corners":"soft","buttons":"pill","shadows":"subtle"},
         "layout":{"width":"standard","density":"balanced"}}
        """)]
    [InlineData(
        2,
        """
        {"schemaVersion":2,"colors":{"primary":"#0f766e","accent":"#f59e0b","text":"#0f172a","background":"#f8fafc"},
         "type":{"baseSize":17,"scale":"balanced","lineHeight":"relaxed"},
         "spacing":{"unit":"roomy","section":"spacious","gutter":"roomy","cardPadding":"comfortable","gap":"loose","rhythm":"relaxed"},
         "motion":{"speed":"fast","easing":"smooth","hoverLift":"subtle"},
         "shape":{"corners":"rounded","cards":"soft","images":"soft","shadows":"strong"},
         "layout":{"width":"wide","density":"airy","sectionWidth":"wide","headingAlign":"center"}}
        """)]
    [InlineData(
        3,
        """
        {"schemaVersion":3,"colors":{"primary":"#1d4ed8","secondary":"#334155","text":"#0b1220","background":"#ffffff"},
         "spacing":{"baseStep":6,"section":"none","gutter":"none","cardPadding":"none","gap":"none","rhythm":"none"},
         "type":{"baseSize":16},"customCss":".x{color:red}"}
        """)]
    public void Stored_json_from_a_shipped_version_parses_and_survives_the_native_route(int schemaVersion, string json)
    {
        ThemeRecipe? stored = ThemeRecipe.Parse(json);

        Assert.NotNull(stored);
        Assert.Equal(ThemeRecipe.CurrentSchemaVersion, stored.SchemaVersion);
        Assert.NotEqual(0, schemaVersion);

        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(ThemeRecipeProjection.Flatten(stored), StringComparer.Ordinal),
            stored);

        // Nothing the native properties own is lost, and the site renders the same stylesheet either way.
        Assert.Equal(Compile(stored), Compile(projected));
        Assert.Equal(stored.ToJson(), projected.ToJson());
    }

    [Fact]
    public void The_backfill_is_idempotent()
    {
        ThemeRecipe stored = Rich();

        ThemeRecipe once = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(ThemeRecipeProjection.Flatten(stored), StringComparer.Ordinal),
            stored);
        ThemeRecipe twice = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(ThemeRecipeProjection.Flatten(once), StringComparer.Ordinal),
            once);

        Assert.Equal(once.ToJson(), twice.ToJson());
        Assert.Equal(Compile(once), Compile(twice));
    }
}
