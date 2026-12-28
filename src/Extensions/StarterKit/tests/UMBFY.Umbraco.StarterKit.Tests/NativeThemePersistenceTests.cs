using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// ADR-0020: native theme properties are the authoritative persisted values and the recipe is the compiled
/// contract. These tests hold the projection complete, round-tripping and deterministic, so a native property
/// cannot be persisted and silently ignored by the CSS compiler.
/// </summary>
public sealed class NativeThemePersistenceTests
{
    /// <summary>
    /// A recipe whose every natively owned value differs from the defaults. Shared with
    /// <see cref="NativeThemeValueSemanticsTests"/>.
    /// </summary>
    /// <param name="logo">
    /// Logo settings. Size and Height are mutually exclusive after Normalize, so each has its own case.
    /// </param>
    internal static ThemeRecipe FullyCustomised(RecipeLogo? logo = null) => new()
    {
        BasedOn = "corporate",
        DarkMode = "auto",
        Colors = new RecipeColors
        {
            Primary = "#112233",
            PrimaryHover = "#223344",
            Secondary = "#334455",
            Accent = "#445566",
            Background = "warm",
            Text = "#556677",
            Heading = "#667788",
            LinkHover = "#778899",
            Dark = "#889900",
        },
        Fonts = new RecipeFonts
        {
            Heading = new RecipeFont { Id = "playfair-display", Name = "Playfair Display", Category = "serif" },
            Body = new RecipeFont { Id = "source-sans-3", Name = "Source Sans 3", Category = "sans-serif" },
            Hosting = "self",
        },
        Type = new RecipeType
        {
            BaseSize = 18,
            Scale = "dramatic",
            HeadingWeight = 800,
            UppercaseHeadings = true,
            LineHeight = "relaxed",
            HeadingLineHeight = "tight",
            HeadingTracking = "wide",
            BodyTracking = "wide",
            ParagraphSpacing = "relaxed",
            BodyWeight = "medium",
            StrongWeight = "bold",
            ListIndent = "wide",
            ListItemSpace = "relaxed",
            TableHeadWeight = "semibold",
            LinkUnderline = "none",
        },
        Shape = new RecipeShape
        {
            Corners = "extra",
            Buttons = "pill",
            ButtonCase = "uppercase",
            Shadows = "strong",
            Cards = "leaf",
            Images = "rounded",
            Inputs = "pill",
            Dropdowns = "extra",
            BorderWidth = "thick",
            CardShadow = "floating",
            DropdownShadow = "elevated",
            HeaderShadow = "soft",
        },
        Layout = new RecipeLayout
        {
            Width = "wide",
            Density = "airy",
            SectionWidth = "extra-wide",
            HeadingAlign = "center",
        },
        Spacing = new RecipeSpacing
        {
            Unit = "roomy",
            Section = "extra",
            Mobile = "reduced",
            Gutter = "roomy",
            CardPadding = "spacious",
            Gap = "loose",
            Rhythm = "relaxed",
        },
        Motion = new RecipeMotion { Speed = "slow", Easing = "gentle", HoverLift = "strong" },
        Logo = logo ?? new RecipeLogo { Size = "xlarge", ShowName = true },
        Breakpoints = new RecipeBreakpoints { Preset = "wide" },
        CustomCss = ".umbfy-custom{color:red}",
        CustomJs = "console.log('umbfy')",
    };

    [Fact]
    public void Flatten_covers_exactly_the_scalar_native_property_catalogue()
    {
        IReadOnlyDictionary<string, string?> flattened = ThemeRecipeProjection.Flatten(new ThemeRecipe());

        // Flatten exists for the one-time backfill, which writes a value into an empty native property. A
        // native collection cannot be written from a scalar, and there is nothing to backfill one from, so a
        // collection is deliberately outside it; so are the font files of a custom font, whose value names
        // Media items and cannot be written back from the URLs the recipe holds; and the ready palette, which
        // only records which palette last filled the Colours tab and is no design value at all (0.105: likewise the
        // font set, which records the pairing last applied to the two font fields). Every other
        // property must be inside.
        Assert.Equal(
            NativeThemeProperties.All
                .Where(p => p.Kind is not (NativeThemeValueKind.Collection or NativeThemeValueKind.MediaFiles or NativeThemeValueKind.Palette or NativeThemeValueKind.FontSet or NativeThemeValueKind.Library))
                .Select(p => p.Alias)
                .OrderBy(a => a, StringComparer.Ordinal),
            flattened.Keys.OrderBy(a => a, StringComparer.Ordinal));

        foreach (NativeThemeProperty outside in NativeThemeProperties.All
                     .Where(p => p.Kind is NativeThemeValueKind.Collection or NativeThemeValueKind.MediaFiles))
        {
            Assert.DoesNotContain(outside.Alias, flattened.Keys);
        }
    }

    [Fact]
    public void Every_native_property_alias_and_recipe_path_is_unique()
    {
        Assert.Equal(NativeThemeProperties.All.Count, NativeThemeProperties.Aliases.Count);
        Assert.Equal(NativeThemeProperties.All.Count, NativeThemeProperties.RecipePaths.Count);
    }

    [Fact]
    public void Every_native_property_belongs_to_a_declared_tab()
    {
        IReadOnlySet<string> tabs = NativeThemeProperties.Tabs.Select(t => t.Alias).ToHashSet(StringComparer.Ordinal);

        Assert.All(NativeThemeProperties.All, p => Assert.Contains(p.Tab, tabs));
    }

    [Fact]
    public void Every_tab_owns_at_least_one_property()
    {
        // An empty tab is an empty backoffice panel; Sections and Components arrive with #433.
        Assert.All(
            NativeThemeProperties.Tabs,
            tab => Assert.Contains(NativeThemeProperties.All, p => p.Tab == tab.Alias));
    }

    [Fact]
    public void Choice_properties_declare_their_allowed_values_and_others_do_not()
    {
        foreach (NativeThemeProperty property in NativeThemeProperties.All)
        {
            if (property.Kind == NativeThemeValueKind.Choice)
            {
                Assert.True(property.Allowed.Count > 1, property.Alias);
                Assert.Equal(property.Allowed.Count, property.Allowed.Distinct(StringComparer.Ordinal).Count());
            }
            else
            {
                Assert.Empty(property.Allowed);
            }
        }
    }

    /// <summary>
    /// The completeness guarantee: flattening a fully customised recipe and projecting it back must reproduce it.
    /// A native property the projection forgets to read loses its value here, so the test fails rather than the
    /// setting silently never reaching the CSS.
    /// </summary>
    [Fact]
    public void Projection_round_trips_every_natively_owned_value()
    {
        ThemeRecipe expected = FullyCustomised().Normalize();

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            ThemeRecipeProjection.Flatten(expected),
            new ThemeRecipe());

        Assert.Equal(expected.ToJson(), actual.ToJson());
    }

    [Fact]
    public void Projection_round_trips_an_explicit_logo_height()
    {
        ThemeRecipe expected = FullyCustomised(new RecipeLogo { Height = 64, ShowName = false }).Normalize();

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            ThemeRecipeProjection.Flatten(expected),
            new ThemeRecipe());

        Assert.Equal(64, actual.Logo?.Height);
        Assert.Null(actual.Logo?.Size);
        Assert.Equal(expected.ToJson(), actual.ToJson());
    }

    [Fact]
    public void Projection_is_deterministic()
    {
        IReadOnlyDictionary<string, string?> values = ThemeRecipeProjection.Flatten(FullyCustomised());

        string first = ThemeRecipeProjection.Project(values, null).ToJson();
        string second = ThemeRecipeProjection.Project(values, null).ToJson();

        Assert.Equal(first, second);
    }

    [Fact]
    public void An_unset_property_falls_back_to_the_stored_recipe()
    {
        ThemeRecipe previous = FullyCustomised().Normalize();

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["colorPrimary"] = "#ABCDEF" },
            previous);

        Assert.Equal("#ABCDEF", actual.Colors?.Primary); // ColorMath.Normalize upper-cases HEX
        Assert.Equal(previous.Colors?.Secondary, actual.Colors?.Secondary);
        Assert.Equal(previous.Type?.BaseSize, actual.Type?.BaseSize);
        Assert.Equal(previous.Spacing?.Section, actual.Spacing?.Section);
        Assert.Equal(previous.CustomCss, actual.CustomCss);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void An_empty_value_on_an_unmigrated_theme_is_not_set_rather_than_a_value(string? raw)
    {
        // Nothing else on this node holds a native value, so the theme has not been migrated: an empty field is
        // an absence, not a clear. The clear case is in NativeThemeValueSemanticsTests.
        ThemeRecipe previous = FullyCustomised().Normalize();

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["spacingSection"] = raw },
            previous);

        Assert.Equal(previous.Spacing?.Section, actual.Spacing?.Section);
    }

    [Fact]
    public void An_explicit_none_is_a_value_not_emptiness()
    {
        ThemeRecipe previous = FullyCustomised().Normalize();
        Assert.Equal("strong", previous.Motion?.HoverLift);

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["motionHoverLift"] = "none" },
            previous);

        Assert.Equal("none", actual.Motion?.HoverLift);
    }

    [Fact]
    public void An_unreadable_toggle_does_not_silently_turn_a_setting_off()
    {
        ThemeRecipe previous = FullyCustomised().Normalize();
        Assert.True(previous.Type?.UppercaseHeadings);

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["typeUppercaseHeadings"] = "yes-please" },
            previous);

        Assert.True(actual.Type?.UppercaseHeadings);
    }

    [Theory]
    [InlineData("1", true)]
    [InlineData("0", false)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void A_toggle_reads_both_umbraco_and_blueprint_spellings(string raw, bool expected)
    {
        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["typeUppercaseHeadings"] = raw },
            new ThemeRecipe { Type = new RecipeType { UppercaseHeadings = !expected } });

        Assert.Equal(expected, actual.Type?.UppercaseHeadings);
    }

    /// <summary>
    /// Until #433 brings the repeating collections onto native properties, the projection must carry them
    /// forward untouched, or saving a theme through the native tabs would drop its section and button styles.
    /// </summary>
    [Fact]
    public void Values_without_a_native_owner_are_carried_forward()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Palette = new RecipePalette
            {
                Schemes = [new RecipeScheme { Id = "umbfy-c1", Name = "Dark", Background = "#101010" }],
            },
            Buttons = new RecipeButtons
            {
                Styles = [new RecipeButtonStyle { Id = "umbfy-btn-1", Name = "Ghost", Base = "outline", Scheme = "brand" }],
                NextId = 2,
            },
            Text = new RecipeTextStyles
            {
                Styles = [new RecipeTextStyle { Id = "umbfy-t1", Name = "Lead", RoleId = "type.body-large", Group = "Body" }],
                NextId = 2,
            },
            Header = new RecipeHeaderAppearance { Background = "#FFFFFF", NavText = "#222222" },
            Footer = new RecipeFooterAppearance { Background = "#101010", BodyText = "#EEEEEE" },
            Overrides = new Dictionary<string, string>(StringComparer.Ordinal) { ["space.4"] = "1.25rem" },
            Locks = ["colors"],
        }.Normalize();

        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal) { ["colorPrimary"] = "#ABCDEF" },
            previous);

        // Normalize may seed the built-in styles alongside the customer's, so assert the custom ones survived
        // rather than that they are alone.
        Assert.Contains("umbfy-c1", actual.Palette?.Schemes?.Select(x => x.Id) ?? []);
        Assert.Contains("umbfy-btn-1", actual.Buttons?.Styles?.Select(x => x.Id) ?? []);
        Assert.Contains("umbfy-t1", actual.Text?.Styles?.Select(x => x.Id) ?? []);
        Assert.Equal("#222222", actual.Header?.NavText);
        Assert.Equal("#eeeeee", actual.Footer?.BodyText); // footer appearance normalises to lower case
        Assert.Equal("1.25rem", actual.Overrides?["space.4"]);
        Assert.Equal(["colors"], actual.Locks);
    }

    [Fact]
    public void A_new_theme_projects_the_normalised_defaults()
    {
        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal),
            null);

        Assert.Equal(new ThemeRecipe().Normalize().ToJson(), actual.ToJson());
    }

    [Fact]
    public void Projection_normalises_unsafe_and_out_of_range_input()
    {
        ThemeRecipe actual = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["typeBaseSize"] = "99",
                ["spacingSection"] = "enormous",
                ["darkMode"] = "always",
                ["colorPrimary"] = "not-a-colour",
            },
            null);

        Assert.InRange(actual.Type!.BaseSize, 15, 20);
        Assert.Null(actual.Spacing?.Section);
        Assert.Equal("off", actual.DarkMode);
        Assert.Equal("#2563EB", actual.Colors?.Primary);
    }
}
