using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// THEME-R05: the Section Style registry — the permanent Base Content Section, named styles with stable
/// sequential ids, and CSS that stays at ADR-0022 level 3 (never out-specifies a block's own settings).
/// </summary>
public sealed class SectionStyleRegistryTests
{
    private static RecipeSections Normalized(params RecipeSectionStyle[] styles) =>
        new RecipeSections { Styles = [.. styles] }.Normalize();

    private static RecipeSectionStyle Named(string id, string? scheme = null, string? padding = null) =>
        new() { Id = id, Name = id.ToUpperInvariant(), Scheme = scheme, Padding = padding };

    // ------------------------------------------------------------------ ids

    [Theory]
    [InlineData("umbfy-section-default", true)]
    [InlineData("umbfy-s1", true)]
    [InlineData("umbfy-s42", true)]
    [InlineData("umbfy-s0", false)]
    [InlineData("umbfy-s", false)]
    [InlineData("umbfy-c1", false)]
    [InlineData("", false)]
    public void IsSectionId_accepts_the_default_and_the_sequential_series(string id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsSectionId(id));

    [Fact]
    public void The_default_id_is_not_read_as_a_sequential_number() =>
        Assert.Null(StyleRegistry.ParseSequentialNumber(StyleRegistry.SectionDefaultId, StyleRegistry.SectionPrefix));

    [Fact]
    public void Section_ids_are_allocated_past_every_id_in_use()
    {
        (string id, int next) = StyleRegistry.Allocate(
            StyleRegistry.SectionPrefix, nextId: 2, existingIds: ["umbfy-s1", "umbfy-s9", StyleRegistry.SectionDefaultId]);

        Assert.Equal("umbfy-s10", id);
        Assert.Equal(11, next);
    }

    // ------------------------------------------------------------------ normalize

    [Fact]
    public void The_base_content_section_is_resolvable_without_being_stored()
    {
        RecipeSections sections = Normalized(Named("umbfy-s1"));

        // Nothing is written into the registry for it: a theme that never customised it compiles unchanged.
        Assert.DoesNotContain(sections.Styles!, s => s.Id == StyleRegistry.SectionDefaultId);

        RecipeSectionStyle @base = Assert.IsType<RecipeSectionStyle>(
            SectionStyleCatalog.Find(SectionStyleCatalog.DefaultId, sections));
        Assert.Equal(SectionStyleCatalog.DefaultName, @base.Name);
        Assert.Equal("comfortable", @base.Padding);
    }

    [Fact]
    public void An_empty_registry_stays_empty()
    {
        RecipeSections sections = new RecipeSections().Normalize();

        Assert.True(sections.IsEmpty);
        Assert.Empty(sections.Styles!);
    }

    [Fact]
    public void A_stored_base_section_is_kept_rather_than_replaced()
    {
        RecipeSections sections = Normalized(new RecipeSectionStyle
        {
            Id = StyleRegistry.SectionDefaultId,
            Name = "Base Content Section",
            Padding = "spacious",
            Scheme = "surface",
        });

        RecipeSectionStyle @base = Assert.Single(sections.Styles!);
        Assert.Equal("spacious", @base.Padding);
        Assert.Equal("surface", @base.Scheme);
    }

    [Theory]
    [InlineData("umbfy-s0")]
    [InlineData("brand")]
    [InlineData("umbfy-c1")]
    [InlineData("umbfy-btn-1")]
    public void Ids_outside_the_series_are_dropped(string id) =>
        Assert.Empty(Normalized(Named(id)).Styles!);

    [Fact]
    public void Duplicate_ids_are_dropped_and_the_first_wins()
    {
        RecipeSections sections = Normalized(Named("umbfy-s1", padding: "none"), Named("umbfy-s1", padding: "extra"));

        RecipeSectionStyle style = Assert.Single(sections.Styles!, s => s.Id == "umbfy-s1");
        Assert.Equal("none", style.Padding);
    }

    [Fact]
    public void NextId_moves_past_the_highest_id_and_never_reuses_a_deleted_number()
    {
        RecipeSections sections = Normalized(Named("umbfy-s3"));

        Assert.Equal(4, sections.NextId);
    }

    [Fact]
    public void NextId_never_goes_backwards()
    {
        RecipeSections sections = new RecipeSections { NextId = 12, Styles = [Named("umbfy-s2")] }.Normalize();

        Assert.Equal(12, sections.NextId);
    }

    [Fact]
    public void The_soft_limit_is_enforced_and_keeps_the_base_section()
    {
        RecipeSections sections = new RecipeSections
        {
            Styles = [.. Enumerable.Range(1, StyleRegistry.SoftMaxStyles + 10).Select(n => Named("umbfy-s" + n))],
        }.Normalize();

        Assert.Equal(StyleRegistry.SoftMaxStyles, sections.Styles!.Count);
        Assert.Equal("umbfy-s1", sections.Styles[0].Id);
    }

    // ------------------------------------------------------------------ field normalization

    [Fact]
    public void Unknown_choices_fall_back_to_inherit()
    {
        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Padding = "huge",
            Border = "dashed",
            Radius = "blob",
            Shadow = "glow",
            Align = "justify",
            Scheme = "not a scheme",
        }.NormalizeFields();

        Assert.Null(style.Padding);
        Assert.Null(style.Border);
        Assert.Null(style.Radius);
        Assert.Null(style.Shadow);
        Assert.Null(style.Align);
        Assert.Null(style.Scheme);
    }

    [Fact]
    public void A_gradient_needs_both_ends_and_defaults_its_angle()
    {
        RecipeSectionStyle half = new RecipeSectionStyle { Id = "umbfy-s1", GradientFrom = "brand" }.NormalizeFields();
        Assert.Null(half.GradientFrom);
        Assert.Null(half.GradientTo);
        Assert.Null(half.GradientAngle);

        RecipeSectionStyle both = new RecipeSectionStyle { Id = "umbfy-s1", GradientFrom = "brand", GradientTo = "soft" }.NormalizeFields();
        Assert.Equal("brand", both.GradientFrom);
        Assert.Equal("soft", both.GradientTo);
        Assert.Equal(135, both.GradientAngle);
    }

    [Fact]
    public void Names_are_trimmed_capped_and_defaulted()
    {
        Assert.Equal(SectionStyleCatalog.UnnamedName, new RecipeSectionStyle { Id = "umbfy-s1" }.NormalizeFields().Name);
        Assert.Equal(
            SectionStyleCatalog.DefaultName,
            new RecipeSectionStyle { Id = StyleRegistry.SectionDefaultId }.NormalizeFields().Name);
        Assert.Equal(40, new RecipeSectionStyle { Id = "umbfy-s1", Name = new string('x', 60) }.NormalizeFields().Name.Length);
    }

    // ------------------------------------------------------------------ CSS

    [Fact]
    public void Padding_beats_the_theme_root_but_not_a_blocks_own_padding_choice()
    {
        string css = SectionStyleCatalog.Css(Normalized(Named("umbfy-s1", padding: "spacious")));

        // One class (0,1,0) outranks the theme root's [data-umbfy-theme] rule...
        Assert.Contains(".umbfy-section-style--umbfy-s1{", css);

        // ...and it sets the variable a block's umbfy-pad-* choice overrides, never the padding itself.
        Assert.Contains("--umbfy-section-space:var(--umbfy-space-24, 6rem);", css);
        Assert.DoesNotContain("padding-block", css);
        Assert.DoesNotContain("--umbfy-block-pad", css);
    }

    [Fact]
    public void Alignment_is_written_behind_where_so_a_blocks_alignment_class_wins()
    {
        string css = SectionStyleCatalog.Css(Normalized(new RecipeSectionStyle { Id = "umbfy-s1", Align = "center" }));

        Assert.Contains(":where(.umbfy-section-style--umbfy-s1){text-align:center;}", css);
    }

    [Fact]
    public void Colours_are_not_a_second_colour_model_they_come_from_the_scheme_classes()
    {
        RecipeSections sections = Normalized(Named("umbfy-s1", scheme: "brand"));
        string css = SectionStyleCatalog.Css(sections);

        Assert.DoesNotContain("--umbfy-s-bg", css);
        Assert.DoesNotContain("--umbfy-color-text", css);
        Assert.DoesNotContain("background-color", css);

        Assert.Equal(
            ["umbfy-section-style--umbfy-s1", "umbfy-scheme", "umbfy-scheme--brand"],
            SectionStyleCatalog.ClassesFor(Assert.Single(sections.Styles!, s => s.Id == "umbfy-s1")));
    }

    [Fact]
    public void A_style_without_a_scheme_renders_only_its_own_class() =>
        Assert.Equal(
            ["umbfy-section-style--umbfy-s1"],
            SectionStyleCatalog.ClassesFor(new RecipeSectionStyle { Id = "umbfy-s1" }));

    [Fact]
    public void A_gradient_paints_the_background_image_between_two_schemes()
    {
        string css = SectionStyleCatalog.Css(Normalized(new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            GradientFrom = "brand",
            GradientTo = "soft",
            GradientAngle = 90,
        }));

        Assert.Contains(
            "background-image:linear-gradient(90deg,var(--umbfy-scheme-brand-bg),var(--umbfy-scheme-soft-bg));",
            css);
        Assert.Contains("color:var(--umbfy-scheme-brand-fg);", css);
    }

    [Fact]
    public void Frame_choices_render_the_expected_declarations()
    {
        string css = SectionStyleCatalog.Css(Normalized(new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Border = "medium",
            Radius = "large",
            Shadow = "strong",
        }));

        Assert.Contains("border:2px solid var(--umbfy-color-border-default);", css);
        Assert.Contains("border-radius:var(--umbfy-radius-large, 1rem);", css);
        Assert.Contains("box-shadow:var(--umbfy-shadow-large,", css);
    }

    [Fact]
    public void A_style_that_declares_nothing_renders_no_rule()
    {
        string css = SectionStyleCatalog.Css(new RecipeSections { Styles = [new RecipeSectionStyle { Id = "umbfy-s1" }] }.Normalize());

        Assert.DoesNotContain("umbfy-s1", css);
    }

    [Fact]
    public void Every_rule_targets_one_style_class_and_nothing_else()
    {
        string css = SectionStyleCatalog.Css(Normalized(
            Named("umbfy-s1", scheme: "brand", padding: "compact"),
            new RecipeSectionStyle { Id = "umbfy-s2", Align = "end", Shadow = "soft" }));

        foreach (string rule in css.Split('\n', System.StringSplitOptions.RemoveEmptyEntries))
        {
            Assert.True(
                rule.StartsWith(".umbfy-section-style--", System.StringComparison.Ordinal) ||
                rule.StartsWith(":where(.umbfy-section-style--", System.StringComparison.Ordinal),
                rule);
        }
    }

    // ------------------------------------------------------------------ catalogue + recipe

    [Fact]
    public void The_class_name_is_the_style_id() =>
        Assert.Equal("umbfy-section-style--umbfy-s1", SectionStyleCatalog.ClassFor("umbfy-s1"));

    [Fact]
    public void Find_returns_the_base_section_for_the_default_id_even_without_a_registry()
    {
        Assert.Equal(StyleRegistry.SectionDefaultId, SectionStyleCatalog.Find(SectionStyleCatalog.DefaultId, null)?.Id);
        Assert.Null(SectionStyleCatalog.Find("umbfy-s9", null));
        Assert.Null(SectionStyleCatalog.Find(null, null));
    }

    [Fact]
    public void The_picker_list_marks_the_base_section_as_the_default()
    {
        ThemeRecipe recipe = new ThemeRecipe { Sections = new RecipeSections { Styles = [Named("umbfy-s1")] } }.Normalize();

        var styles = SectionStyleCatalog.For(recipe);

        Assert.Collection(
            styles,
            s => Assert.True(s.IsDefault && s.BuiltIn && s.Id == StyleRegistry.SectionDefaultId),
            s => Assert.True(!s.IsDefault && !s.BuiltIn && s.Id == "umbfy-s1"));
    }

    [Fact]
    public void A_recipe_round_trips_its_section_styles()
    {
        ThemeRecipe recipe = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [Named("umbfy-s1", scheme: "brand", padding: "extra")], NextId = 2 },
        }.Normalize();

        ThemeRecipe parsed = Assert.IsType<ThemeRecipe>(ThemeRecipe.Parse(recipe.ToJson()));

        RecipeSectionStyle style = Assert.Single(parsed.Sections!.Styles!, s => s.Id == "umbfy-s1");
        Assert.Equal("brand", style.Scheme);
        Assert.Equal("extra", style.Padding);
        Assert.Equal(2, parsed.Sections.NextId);
    }

    [Fact]
    public void Normalizing_a_recipe_leaves_no_registry_until_a_style_exists()
    {
        Assert.Null(new ThemeRecipe().Normalize().Sections);
        Assert.Equal(
            StyleRegistry.SectionDefaultId,
            SectionStyleCatalog.For(new ThemeRecipe().Normalize())[0].Id);
    }

    [Fact]
    public void The_projection_carries_section_styles_forward_untouched()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [Named("umbfy-s1", scheme: "muted")] },
        }.Normalize();

        ThemeRecipe projected = ThemeRecipeProjection.Project(new Dictionary<string, string?>(), previous);

        Assert.Equal("muted", Assert.Single(projected.Sections!.Styles!, s => s.Id == "umbfy-s1").Scheme);
    }

    [Fact]
    public void The_compiled_theme_CSS_carries_the_section_style_rules()
    {
        ThemeRecipe recipe = new ThemeRecipe
        {
            Sections = new RecipeSections { Styles = [Named("umbfy-s1", scheme: "brand", padding: "compact")] },
        }.Normalize();

        ThemeBuildResult built = ThemeRecipeBuilder.Build(recipe, "umbfy.design.sections", "Sections");

        Assert.Contains(".umbfy-section-style--umbfy-s1{", built.ExtraCss);
        Assert.Contains("--umbfy-section-space:var(--umbfy-space-8, 2rem);", built.ExtraCss);
    }
}
