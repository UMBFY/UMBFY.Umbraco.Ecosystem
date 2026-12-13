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
        // A dark band switches text to the theme's inverse colour, as a dark background does.
        Assert.Contains("umbfy-on-dark", look.Classes);
        Assert.Equal("color:var(--umbfy-color-text-inverse);", look.InlineStyle);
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
