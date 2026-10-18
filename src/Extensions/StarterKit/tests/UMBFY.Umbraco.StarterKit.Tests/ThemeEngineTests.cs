using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ThemeEngineTests
{
    private static (ThemeRegistry Registry, ThemeConfigurationValidator Validator, ThemeInheritanceResolver Inheritance) CreateStack()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeRegistry registry = new(validator);
        ThemeInheritanceResolver inheritance = new(registry, validator);
        return (registry, validator, inheritance);
    }

    private static ThemeResolver CreateResolver(ThemeRegistry registry, ThemeInheritanceResolver inheritance) =>
        new(registry, Options.Create(new StarterKitOptions()), inheritance);

    [Fact]
    public void Registry_RegistersNeutralTheme()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        ThemeDefinition theme = NeutralTestTheme.Create();
        registry.Register(theme);

        Assert.True(registry.TryGet(StarterKitConstants.DefaultThemeId, out ThemeDefinition? found));
        Assert.NotNull(found);
        Assert.Equal("Neutral", found!.Metadata.Name);
        Assert.True(found.Metadata.IsBuiltIn);
        Assert.Single(registry.GetAll());
    }

    [Fact]
    public void Registry_RejectsDuplicateThemeIds()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => registry.Register(NeutralTestTheme.Create()));

        Assert.Contains("already registered", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Registry_RejectsManagedOverwriteOfBuiltIn()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeDefinition attempt = NeutralTestTheme.Create() with
        {
            Metadata = ThemeMetadata.Neutral with { IsBuiltIn = false, Name = "Hijack" },
        };

        Assert.Throws<InvalidOperationException>(() => registry.UpsertManaged(attempt));
    }

    [Fact]
    public void Resolver_ResolvesDefaultThemeAndTokens()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeResolver resolver = CreateResolver(registry, inheritance);

        ThemeDefinition active = resolver.ResolveActiveTheme();
        DesignTokens tokens = resolver.ResolveTokens();

        Assert.Equal(StarterKitConstants.DefaultThemeId, active.Metadata.Id);
        Assert.Equal(ColorPalette.NeutralDefaults.Accent, tokens.Colors.Accent);
        Assert.Equal(
            ColorPalette.NeutralDefaults.Background,
            resolver.TryGetTokenValue(DesignTokenIds.ColorBackground));
    }

    [Fact]
    public void Resolver_ThrowsForMissingTheme()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeResolver resolver = new(
            registry,
            Options.Create(new StarterKitOptions { ActiveThemeId = "missing.theme" }),
            inheritance);

        Assert.Throws<KeyNotFoundException>(() => resolver.ResolveActiveTheme());
    }

    [Fact]
    public void ThemeConfigurationValidator_RejectsInvalidColorScheme()
    {
        ThemeConfigurationValidator validator = new(new DesignTokenValidator());
        ThemeConfiguration invalid = ThemeConfiguration.CreateNeutral() with
        {
            PreferredColorScheme = "sepia",
        };

        ThemeConfigurationValidationResult result = validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("PreferredColorScheme", StringComparison.Ordinal));
    }

    [Fact]
    public void Inheritance_MergesParentChildTokens()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());

        DesignTokens childTokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = ColorPalette.NeutralDefaults with { Accent = "#112233" },
        };
        ThemeDefinition child = new(
            new ThemeMetadata(
                "umbfy.theme.child",
                "Child",
                "1.0.0",
                StarterKitConstants.DefaultThemeId,
                "Child theme",
                Category: ThemeConstants.ThemeCategoryCustomer),
            ThemeConfiguration.CreateNeutral() with
            {
                ThemeId = "umbfy.theme.child",
                Tokens = childTokens,
                SparseTokenOverrides = new Dictionary<string, string>
                {
                    [DesignTokenIds.Space4] = "2rem",
                },
            });
        registry.UpsertManaged(child);

        EffectiveTheme effective = inheritance.ResolveEffective("umbfy.theme.child");
        Assert.Equal("#112233", effective.Tokens.Colors.Accent);
        Assert.Equal(2, effective.InheritanceChain.Count);
        Assert.Equal("2rem", ThemeTokenMerger.ToEffectiveFlatMap(effective.Tokens, child.Configuration.SparseTokenOverrides)[DesignTokenIds.Space4]);
        Assert.Equal("umbfy.theme.child", effective.Provenance[DesignTokenIds.Space4].ThemeId);
    }

    [Fact]
    public void Inheritance_RejectsCircularParents()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeDefinition a = new(
            new ThemeMetadata("umbfy.theme.a", "A", "1.0.0", "umbfy.theme.b", "A"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.a" });
        ThemeDefinition b = new(
            new ThemeMetadata("umbfy.theme.b", "B", "1.0.0", "umbfy.theme.a", "B"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.b" });
        registry.UpsertManaged(a);
        registry.UpsertManaged(b);

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(
            () => inheritance.ResolveEffective("umbfy.theme.a"));
        Assert.Contains("Circular", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Inheritance_RejectsMissingParent()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        ThemeDefinition orphan = new(
            new ThemeMetadata("umbfy.theme.orphan", "Orphan", "1.0.0", "umbfy.theme.missing", "Orphan"),
            ThemeConfiguration.CreateNeutral() with { ThemeId = "umbfy.theme.orphan" });
        registry.UpsertManaged(orphan);

        Assert.Throws<KeyNotFoundException>(() => inheritance.ResolveEffective("umbfy.theme.orphan"));
    }

    [Fact]
    public void ButtonAndComponentPresets_ResolveFromNeutral()
    {
        (ThemeRegistry registry, _, ThemeInheritanceResolver inheritance) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        EffectiveTheme effective = inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);

        Assert.Contains("umbfy.preset.hero.default", effective.ComponentPresets.Keys);
        Assert.Contains("umbfy.button.primary", effective.ButtonPresets.Keys);
        Assert.Equal(ButtonStylePreset.VariantPrimary, effective.ButtonPresets["umbfy.button.primary"].Variant);
    }

    [Fact]
    public void ColorScheme_SystemEmitsPrefersMedia()
    {
        (ThemeRegistry registry, _, _) = CreateStack();
        registry.Register(NeutralTestTheme.Create());
        ThemeColorSchemeResolver schemes = new(registry, new CssVariableGenerator());
        string css = schemes.GenerateColorSchemeCss(
            DesignTokens.CreateNeutralDefaults(),
            ThemeConfiguration.ColorSchemeSystem);

        Assert.Contains("prefers-color-scheme: dark", css, StringComparison.Ordinal);
        Assert.Contains("color-scheme: light dark", css, StringComparison.Ordinal);
    }

    [Fact]
    public void InteractionTracking_IsExtensionOnly()
    {
        IInteractionTrackingExtensionPoint point = new NullInteractionTrackingExtensionPoint();
        Assert.Equal("umbfy.interaction-tracking.none", point.CapabilityId);
        InteractionTrackingDescriptor descriptor = new(
            "preset.click",
            "button_click",
            new Dictionary<string, string> { ["label"] = "cta" },
            "none",
            "analytics",
            "hero",
            "int-1");
        Assert.Equal("button_click", descriptor.EventName);
    }
}
