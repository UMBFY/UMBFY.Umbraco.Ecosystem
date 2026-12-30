using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Issue #433 / ADR-0022 level 3: a block picks one of the page theme's section styles, the renderer turns that
/// id into the style's classes, and the block's own Background (level 5) still wins.
/// </summary>
public sealed class SectionStyleBlockTests
{
    private const string Pev = StarterKitSchemaVersions.PropertyEditorValue;
    private static readonly Guid DarkKey = Guid.Parse("22222222-3333-4444-8555-666666666661");
    private static readonly Guid PlainKey = Guid.Parse("22222222-3333-4444-8555-666666666662");
    private static readonly Guid CustomKey = Guid.Parse("22222222-3333-4444-8555-666666666663");

    private static string Id(Guid key) => StyleRegistry.SectionIdFor(key);

    private static RecipeSections Registry() => new()
    {
        Styles =
        [
            new RecipeSectionStyle { Id = Id(DarkKey), Name = "Dark band", Scheme = "dark", Padding = "spacious" },
            new RecipeSectionStyle { Id = Id(PlainKey), Name = "Framed", Radius = "rounded", Border = "1px" },
            new RecipeSectionStyle { Id = Id(CustomKey), Name = "Forest", Scheme = "forest" },
        ],
    };

    private static ActiveSectionStyles Active()
    {
        ActiveSectionStyles active = new();
        active.Set(Registry().Normalize());
        return active;
    }

    private static BlockAppearance Map(IActiveSectionStyles? sections, params (string Alias, object? Value)[] values)
    {
        IPublishedElement settings = Fake.Element("settings", values);
        return new BlockAppearanceMapper(new FakeMediaResolver(), new ComponentVariantResolver(), null, sections)
            .Map(null, settings);
    }

    private static string Value(string styleId) =>
        $$"""{"schemaVersion":"{{Pev}}","mode":"preset","styleId":"{{styleId}}"}""";

    // ------------------------------------------------------------------ resolving an id

    [Fact]
    public void NoValue_And_TheBaseSection_AddNothing()
    {
        ActiveSectionStyles active = Active();
        Assert.Empty(active.ClassesFor(null));
        Assert.Empty(active.ClassesFor("   "));
        Assert.Empty(active.ClassesFor(SectionStyleCatalog.DefaultId));
    }

    [Fact]
    public void AnIdTheThemeDoesNotDefine_AddsNothing()
    {
        // A page moved to another theme, or a style deleted on the theme: the block keeps the base band rather
        // than render a class no stylesheet defines.
        Assert.Empty(Active().ClassesFor(Id(Guid.NewGuid())));
        Assert.Empty(Active().ClassesFor("javascript:alert(1)"));
    }

    [Fact]
    public void AStyleWithAScheme_BringsTheSchemeClasses()
    {
        Assert.Equal(
            [SectionStyleCatalog.ClassFor(Id(DarkKey)), "umbfy-scheme", "umbfy-scheme--dark"],
            Active().ClassesFor(Id(DarkKey)));
    }

    [Fact]
    public void AStyleWithoutAScheme_IsItsOwnClassOnly()
    {
        Assert.Equal([SectionStyleCatalog.ClassFor(Id(PlainKey))], Active().ClassesFor(Id(PlainKey)));
    }

    [Fact]
    public void AThemesOwnScheme_AlsoCarriesTheCustomMarker()
    {
        // The component stylesheet reads umbfy-scheme--custom for "not one of the twelve built-ins".
        Assert.Equal(
            [SectionStyleCatalog.ClassFor(Id(CustomKey)), "umbfy-scheme", "umbfy-scheme--forest", "umbfy-scheme--custom"],
            Active().ClassesFor(Id(CustomKey)));
    }

    [Fact]
    public void WithNoThemeResolved_NothingIsAdded()
    {
        ActiveSectionStyles empty = new();
        Assert.Null(empty.Sections);
        Assert.Empty(empty.ClassesFor(Id(DarkKey)));
    }

    // ------------------------------------------------------------------ rendering a block

    [Fact]
    public void ThePickedStyle_RendersItsClasses()
    {
        BlockAppearance look = Map(Active(), ("sectionStyle", Value(Id(DarkKey))));
        Assert.Contains(SectionStyleCatalog.ClassFor(Id(DarkKey)), look.Classes);
        Assert.Contains("umbfy-scheme--dark", look.Classes);
        // The text colour is the scheme's own (0.107), which is readable on it in every theme.
        Assert.Contains("umbfy-on-dark", look.Classes);
        Assert.Null(look.InlineStyle);
    }

    [Fact]
    public void ALightStyle_LeavesTextAlone()
    {
        BlockAppearance look = Map(Active(), ("sectionStyle", Value(Id(PlainKey))));
        Assert.Equal([SectionStyleCatalog.ClassFor(Id(PlainKey))], look.Classes);
        Assert.Null(look.InlineStyle);
    }

    [Fact]
    public void InheritAndRubbish_RenderAsTheBaseBand()
    {
        Assert.Empty(Map(Active(), ("sectionStyle", $$"""{"schemaVersion":"{{Pev}}","mode":"inherit"}""")).Classes);
        Assert.Empty(Map(Active(), ("sectionStyle", "not json")).Classes);
        Assert.Empty(Map(Active(), ("sectionStyle", Value(Id(Guid.NewGuid())))).Classes);
    }

    // ------------------------------------------------------------------ the theme's Base Content Section

    private static ActiveSectionStyles WithEditedBase(bool band)
    {
        RecipeSections sections = new()
        {
            Styles = [new RecipeSectionStyle { Id = SectionStyleCatalog.DefaultId, Scheme = "soft", Radius = "large" }, .. Registry().Styles!],
        };
        ActiveSectionStyles active = new() { ContentBand = band };
        active.Set(sections.Normalize());
        return active;
    }

    [Fact]
    public void ABandOnThemeDefault_TakesTheEditedBase()
    {
        // The setting an editor changes on the Theme (Sections, Base Content Section) has to reach every band
        // that leaves Section style on "Theme default", not only one that picks the base by name.
        string[] expected = [SectionStyleCatalog.ClassFor(SectionStyleCatalog.DefaultId), "umbfy-scheme", "umbfy-scheme--soft"];

        Assert.Equal(expected, Map(WithEditedBase(band: true)).Classes);
        Assert.Equal(expected, Map(WithEditedBase(band: true), ("sectionStyle", $$"""{"schemaVersion":"{{Pev}}","mode":"inherit"}""")).Classes);
        Assert.Equal(expected, Map(WithEditedBase(band: true), ("sectionStyle", "not json")).Classes);
    }

    [Fact]
    public void ABlockInsideAnotherBlock_DoesNotTakeTheBaseASecondTime()
    {
        Assert.Empty(Map(WithEditedBase(band: false)).Classes);
        Assert.Empty(Map(WithEditedBase(band: false), ("sectionStyle", $$"""{"schemaVersion":"{{Pev}}","mode":"inherit"}""")).Classes);
    }

    [Fact]
    public void ABandsOwnPick_StillWinsOverTheBase()
    {
        BlockAppearance look = Map(WithEditedBase(band: true), ("sectionStyle", Value(Id(DarkKey))));

        Assert.Contains(SectionStyleCatalog.ClassFor(Id(DarkKey)), look.Classes);
        Assert.DoesNotContain(SectionStyleCatalog.ClassFor(SectionStyleCatalog.DefaultId), look.Classes);
    }

    [Fact]
    public void AnUntouchedBase_StillAddsNothingToABand()
    {
        ActiveSectionStyles active = new() { ContentBand = true };
        active.Set(Registry().Normalize());

        Assert.Empty(Map(active).Classes);
    }

    [Fact]
    public void ABlockBackground_KeepsTheFrame_ButWinsTheColours()
    {
        // ADR-0022: block settings (level 5) beat a named style (level 3). Only one scheme class is ever on an
        // element, so the two never compete in the cascade.
        BlockAppearance look = Map(
            Active(),
            ("sectionStyle", Value(Id(DarkKey))),
            ("background", $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"scheme","schemeId":"brand"}"""));

        Assert.Contains(SectionStyleCatalog.ClassFor(Id(DarkKey)), look.Classes);
        Assert.Contains("umbfy-scheme--brand", look.Classes);
        Assert.DoesNotContain("umbfy-scheme--dark", look.Classes);
        Assert.Single(look.Classes, c => c.StartsWith("umbfy-scheme--", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------ the older "Theme colour" (ADR-0034)

    private static string OlderPrimary() =>
        $$"""{"schemaVersion":"{{Pev}}","mode":"preset","kind":"semantic","colorTokenId":"color.primary"}""";

    [Fact]
    public void AColourStyle_PickedOnTheBlock_ReplacesTheOlderThemeColour()
    {
        // Starter content saved the older "Theme colour" Background on most bands; a coloured Section style the
        // editor picks afterwards is the colour choice that counts.
        BlockAppearance look = Map(Active(), ("sectionStyle", Value(Id(DarkKey))), ("background", OlderPrimary()));

        Assert.Contains("umbfy-scheme--dark", look.Classes);
        Assert.DoesNotContain("umbfy-has-bg", look.Classes);
        Assert.True(look.InlineStyle is null || !look.InlineStyle.Contains("background-color", StringComparison.Ordinal));
    }

    [Fact]
    public void AStyleWithInkOnly_AlsoReplacesTheOlderThemeColour()
    {
        ActiveSectionStyles active = new();
        string ink = Id(Guid.Parse("22222222-3333-4444-8555-666666666664"));
        active.Set(new RecipeSections
        {
            Styles = [new RecipeSectionStyle { Id = ink, Name = "Ink", HeadingColor = "#123456" }],
        }.Normalize());

        BlockAppearance look = Map(active, ("sectionStyle", Value(ink)), ("background", OlderPrimary()));

        Assert.Contains(SectionStyleCatalog.InkClassFor(ink), look.Classes);
        Assert.DoesNotContain("umbfy-has-bg", look.Classes);
    }

    [Fact]
    public void AColourStyle_MarksTheBlock_SoBuiltInBandsStepAside()
    {
        // The CTA Banner and Newsletter banner paint a brand band of their own; the class tells the stylesheet
        // the band's colours are the style's.
        Assert.Contains(BlockAppearanceMapper.SectionColoursClass, Map(Active(), ("sectionStyle", Value(Id(DarkKey)))).Classes);
        Assert.DoesNotContain(BlockAppearanceMapper.SectionColoursClass, Map(Active(), ("sectionStyle", Value(Id(PlainKey)))).Classes);
        Assert.DoesNotContain(
            BlockAppearanceMapper.SectionColoursClass,
            Map(Active(), ("sectionStyle", Value(Id(DarkKey))), ("background", """{"kind":"custom","customColor":"#ff0000"}""")).Classes);
    }

    [Theory]
    [InlineData("#1E3A8A", true)]
    [InlineData("#FAFAF7", false)]
    public void AStyleWithAHexBackground_IsADarkBand_WhenTheColourIsDark(string hex, bool dark)
    {
        // The hex becomes a generated scheme; its id carries the colour, so a navy band gets light text and its
        // ghost and text-link buttons stay readable.
        ActiveSectionStyles active = new();
        string id = Id(Guid.Parse("22222222-3333-4444-8555-666666666665"));
        active.Set(new RecipeSections { Styles = [new RecipeSectionStyle { Id = id, Name = "Hex", Scheme = hex }] }.Normalize());

        BlockAppearance look = Map(active, ("sectionStyle", Value(id)));

        Assert.Equal(dark, look.Classes.Contains("umbfy-on-dark"));
    }

    [Fact]
    public void AStyleWithoutColours_KeepsTheOlderThemeColour()
    {
        // A frame-only style is not a colour choice: the block's own colour stays.
        BlockAppearance look = Map(Active(), ("sectionStyle", Value(Id(PlainKey))), ("background", OlderPrimary()));

        Assert.Contains("umbfy-has-bg", look.Classes);
        Assert.Contains(SectionStyleCatalog.ClassFor(Id(PlainKey)), look.Classes);
        Assert.Contains("background-color:var(--umbfy-color-primary)", look.InlineStyle);
    }

    [Fact]
    public void ThemeDefault_KeepsTheOlderThemeColour()
    {
        BlockAppearance look = Map(Active(), ("background", OlderPrimary()));

        Assert.Contains("umbfy-has-bg", look.Classes);
    }

    [Theory]
    [InlineData("""{"kind":"custom","customColor":"#ff0000"}""", "umbfy-has-bg")]
    [InlineData("""{"kind":"gradient","gradient":{"from":"brand","to":"accent"}}""", "umbfy-has-bg")]
    public void ACurrentBackgroundChoice_StillWinsOverAColourStyle(string background, string expected)
    {
        BlockAppearance look = Map(Active(), ("sectionStyle", Value(Id(DarkKey))), ("background", background));

        Assert.Contains(expected, look.Classes);
        Assert.DoesNotContain("umbfy-scheme--dark", look.Classes);
    }

    [Fact]
    public void ABlockSpacingChoice_StillWins_ThroughTheVarChain()
    {
        // The style sets --umbfy-section-space; the block's own spacing sets --umbfy-block-pad, which the
        // stylesheet reads first. Both can sit on the element.
        BlockAppearance look = Map(
            Active(),
            ("sectionStyle", Value(Id(DarkKey))),
            ("spacing", $$"""{"schemaVersion":"{{Pev}}","mode":"preset","preset":"compact"}"""));

        Assert.Contains(SectionStyleCatalog.ClassFor(Id(DarkKey)), look.Classes);
        Assert.Contains("umbfy-pad-compact", look.Classes);
        Assert.Contains("--umbfy-section-space", SectionStyleCatalog.Css(Registry().Normalize()));
    }

    [Fact]
    public void WithoutTheAccessor_TheRendererIgnoresTheProperty()
    {
        // Header and footer blocks mapped before a theme is resolved, and the unit tests of other components.
        Assert.Empty(Map(null, ("sectionStyle", Value(Id(DarkKey)))).Classes);
    }

    // ------------------------------------------------------------------ schema

    [Fact]
    public void TheBlockPickerHasItsOwnDataType_NotTheRetired069One()
    {
        Assert.DoesNotContain(StarterKitDataTypeCatalog.SectionStyleKey, RetiredSchema.DataTypes);
        Assert.Contains(StarterKitDataTypeCatalog.SectionStylePickerKey, RetiredSchema.DataTypes);
        Assert.Equal(
            PropertyEditorCatalog.SectionStylePicker,
            StarterKitDataTypeCatalog.UmbFyEditorUiByDataTypeName[StarterKitDataTypeCatalog.SectionStyleName]);
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.SectionStylePicker);
    }

    [Fact]
    public void TheValueContract_StoresOnlyAnId()
    {
        SectionStyleValue named = SectionStyleValue.Named(Id(DarkKey));
        Assert.Equal(StyleValueMode.Preset, named.Mode);
        Assert.Equal(Id(DarkKey), named.StyleId);
        Assert.Equal(StyleValueMode.Inherit, SectionStyleValue.Inherit().Mode);
        Assert.Null(SectionStyleValue.Inherit().StyleId);
    }

    [Fact]
    public void ThePaletteOffersTheThemesStyles_BaseFirst()
    {
        ThemeRecipe recipe = new ThemeRecipe { Sections = Registry() }.Normalize();
        IReadOnlyList<DesignSectionStyle> offered = SectionStyleCatalog.For(recipe);

        Assert.True(offered[0].IsDefault);
        Assert.Equal(SectionStyleCatalog.DefaultName, offered[0].Name);
        Assert.Equal(4, offered.Count);
        DesignSectionStyle dark = offered.Single(s => s.Id == Id(DarkKey));
        Assert.Equal("dark", dark.Scheme);
        Assert.Equal("spacious", dark.Padding);
        Assert.Equal("rounded", offered.Single(s => s.Id == Id(PlainKey)).Radius);
    }
}
