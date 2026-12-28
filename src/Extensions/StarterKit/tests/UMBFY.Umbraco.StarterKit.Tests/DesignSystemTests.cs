using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class DesignSystemTests
{
    private readonly DesignTokenValidator _validator = new();

    [Fact]
    public void NeutralDefaults_UseStableTokenIdentifiers()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        IReadOnlyDictionary<string, string> map = tokens.ToFlatTokenMap();

        Assert.Equal(StarterKitSchemaVersions.DesignTokens, tokens.SchemaVersion);
        Assert.Equal("#F7F7F5", map[DesignTokenIds.ColorBackground]);
        Assert.Equal("#2F5D50", map[DesignTokenIds.ColorAccent]);
        Assert.Equal("#2563EB", map[DesignTokenIds.ColorPrimary]);
        Assert.Contains(DesignTokenIds.FontFamilySans, map.Keys);
        Assert.Contains(DesignTokenIds.Space4, map.Keys);
        Assert.Contains(DesignTokenIds.Space32, map.Keys);
        Assert.Contains(DesignTokenIds.ContainerDefault, map.Keys);
        Assert.Contains(DesignTokenIds.ContainerExtraWide, map.Keys);
        Assert.Contains(DesignTokenIds.BreakpointMd, map.Keys);
        Assert.Contains(DesignTokenIds.BreakpointDesktop, map.Keys);
        Assert.Contains(DesignTokenIds.RadiusMedium, map.Keys);
        Assert.Contains(DesignTokenIds.ShadowMedium, map.Keys);
        Assert.Contains(DesignTokenIds.MotionDurationNormal, map.Keys);
        Assert.Contains($"{DesignTokenIds.TypeH1}.size", map.Keys);
        Assert.All(DesignTokenIds.Sk00Ids, id => Assert.True(map.ContainsKey(id), $"Missing SK-00 token {id}"));
    }

    [Fact]
    public void NeutralDefaults_DoNotUseUmbfyBrandPurple()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        string flat = string.Join('|', tokens.ToFlatTokenMap().Values);
        Assert.DoesNotContain("#7C3AED", flat, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("#6366F1", flat, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("purple", flat, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void NeutralDefaults_PreferSystemFontStacks()
    {
        TypographyScale typography = TypographyScale.NeutralDefaults;
        Assert.Contains("system-ui", typography.SansFamily, StringComparison.Ordinal);
        Assert.DoesNotContain("IBM Plex", typography.SansFamily, StringComparison.Ordinal);
    }

    [Fact]
    public void Validator_RejectsInvalidColorAndSchema()
    {
        DesignTokens invalid = DesignTokens.CreateNeutralDefaults() with
        {
            SchemaVersion = "wrong",
            Colors = ColorPalette.NeutralDefaults with { Accent = "not-a-color" },
        };

        DesignTokenValidationResult result = _validator.Validate(invalid);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("schema version", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Errors, error => error.Contains(DesignTokenIds.ColorAccent, StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_AcceptsRgbaColors()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = ColorPalette.NeutralDefaults with
            {
                Accent = "rgba(47, 93, 80, 0.9)",
            },
        };

        Assert.True(_validator.Validate(tokens).IsValid);
    }

    [Fact]
    public void Validator_RejectsExtensionCollisionWithBuiltInId()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ColorAccent] = "#000000",
            },
        };

        DesignTokenValidationResult result = _validator.Validate(tokens);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("collides", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Validator_RejectsInvalidShadowExpression()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Shadows = ShadowScale.NeutralDefaults with
            {
                Medium = "url(javascript:alert(1))",
            },
        };

        DesignTokenValidationResult result = _validator.Validate(tokens);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains(DesignTokenIds.ShadowMedium, StringComparison.Ordinal));
    }

    [Fact]
    public void Validator_RejectsDescendingBreakpoints()
    {
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Breakpoints = BreakpointSettings.NeutralDefaults with
            {
                Tablet = "90rem",
                Desktop = "40rem",
            },
        };

        DesignTokenValidationResult result = _validator.Validate(tokens);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("ascending", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Serializer_RoundTripsDeterministically()
    {
        DesignTokens original = DesignTokens.CreateNeutralDefaults() with
        {
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["custom.radius"] = "0.5rem",
            },
        };

        string first = DesignTokenSerializer.Serialize(original);
        DesignTokens restored = DesignTokenSerializer.Deserialize(first);
        string second = DesignTokenSerializer.Serialize(restored);

        Assert.Equal(first, second);
        Assert.Equal(original.SchemaVersion, restored.SchemaVersion);
        Assert.Equal(original.Colors.Accent, restored.Colors.Accent);
        Assert.Equal("0.5rem", restored.Extensions["custom.radius"]);
        Assert.Equal(original.Colors.ResolvedBrand.Primary, restored.Colors.ResolvedBrand.Primary);
        Assert.True(_validator.Validate(restored).IsValid);
    }

    [Fact]
    public void Serializer_AcceptsSk00MinimalDocument()
    {
        // SK-00 shaped JSON (no SK-01 optional sections)
        string sk00Json = """
            {
              "schemaVersion": "umbfy.starterkit.design-tokens/1",
              "colors": {
                "background": "#F7F7F5",
                "surface": "#FFFFFF",
                "foreground": "#1A1A1A",
                "muted": "#6B6B6B",
                "border": "#D9D9D4",
                "accent": "#2F5D50",
                "accentForeground": "#FFFFFF"
              },
              "typography": {
                "sansFamily": "system-ui, sans-serif",
                "displayFamily": "system-ui, sans-serif",
                "baseSize": "1rem",
                "largeSize": "1.25rem",
                "extraLargeSize": "1.75rem",
                "regularWeight": 400,
                "boldWeight": 700,
                "baseLineHeight": "1.5"
              },
              "spacing": {
                "space1": "0.25rem",
                "space2": "0.5rem",
                "space3": "0.75rem",
                "space4": "1rem",
                "space6": "1.5rem",
                "space8": "2rem"
              },
              "containers": {
                "narrow": "40rem",
                "default": "64rem",
                "wide": "80rem"
              },
              "breakpoints": {
                "small": "40rem",
                "medium": "48rem",
                "large": "64rem",
                "extraLarge": "80rem"
              },
              "extensions": {}
            }
            """;

        DesignTokens restored = DesignTokenSerializer.Deserialize(sk00Json);
        Assert.Equal("#2F5D50", restored.Colors.Accent);
        Assert.Equal(DesignTokenIds.Space4, DesignTokenIds.Space4);
        Assert.Equal("1rem", restored.Spacing.Space4);
        Assert.Equal(BorderRadiusScale.NeutralDefaults.Medium, restored.ResolvedRadii.Medium);
        Assert.True(_validator.Validate(restored).IsValid);
    }

    [Fact]
    public void TokenIds_AreStableAndUnique()
    {
        Assert.Equal(DesignTokenIds.All.Count, DesignTokenIds.All.Distinct(StringComparer.Ordinal).Count());
        Assert.Contains(DesignTokenIds.ColorBackground, DesignTokenIds.All);
        Assert.Contains(DesignTokenIds.ColorPrimary, DesignTokenIds.All);
        Assert.Contains(DesignTokenIds.BreakpointXl, DesignTokenIds.All);
        Assert.Contains(DesignTokenIds.MotionEasingEntrance, DesignTokenIds.All);
    }

    [Fact]
    public void SpacingScale_ResolvesCanonicalPresets()
    {
        SpacingScale scale = SpacingScale.NeutralDefaults;
        Assert.Equal("0", scale.ResolveStep(0));
        Assert.Equal("1rem", scale.ResolveStep(4));
        Assert.Equal("8rem", scale.ResolveStep(32));
        Assert.Equal("1.5rem", SpacingPresetMap.Resolve(scale, SpacingPreset.Comfortable));
        Assert.Equal("3rem", SpacingPresetMap.Resolve(scale, SpacingPreset.ExtraSpacious));
    }

    [Fact]
    public void Typography_SupportsFluidClampRoles()
    {
        TypographyRole h1 = TypographyScale.NeutralDefaults.ResolvedRoles[DesignTokenIds.TypeH1];
        Assert.StartsWith("clamp(", h1.FontSize, StringComparison.Ordinal);
        Assert.True(CssValueValidation.IsFontSize(h1.FontSize));
        Assert.True(_validator.Validate(DesignTokens.CreateNeutralDefaults()).IsValid);
    }

    [Fact]
    public void DesignPresets_ResolveAndValidate()
    {
        foreach (string id in DesignPresets.AllIds)
        {
            DesignTokens tokens = DesignPresets.Resolve(id);
            DesignTokenValidationResult result = _validator.Validate(tokens);
            Assert.True(result.IsValid, $"{id}: {result.FailureMessage}");
        }

        Assert.Equal("#0F172A", DesignPresets.NeutralDark().Colors.Background);
    }

    [Fact]
    public void AppearanceResolver_MergesSectionOverridesWithPrecedence()
    {
        AppearanceResolver resolver = new(_validator);
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        ComponentAppearanceSettings component = ComponentAppearanceSettings.TextSectionDefaults;
        ComponentAppearanceSettings section = component with
        {
            BackgroundTokenId = DesignTokenIds.ColorSurfaceSecondary,
            SpacingPreset = SpacingPreset.Spacious,
            BorderRadius = BorderRadiusPreset.Medium,
        };

        ResolvedAppearance resolved = resolver.Resolve(tokens, component, section);
        Assert.Equal(DesignTokenIds.ColorSurfaceSecondary, resolved.BackgroundTokenId);
        Assert.Equal(SpacingPreset.Spacious, resolved.SpacingPreset);
        Assert.Equal(tokens.ResolvedRadii.Medium, resolved.ResolvedRadiusCss);
        Assert.Equal(AppearanceSource.SectionSettings, resolved.Sources["background"]);
    }

    [Fact]
    public void AppearanceResolver_RejectsUnknownTokenIds()
    {
        AppearanceResolver resolver = new(_validator);
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        ComponentAppearanceSettings broken = ComponentAppearanceSettings.TextSectionDefaults with
        {
            BackgroundTokenId = "color.does-not-exist",
        };

        Assert.Throws<InvalidOperationException>(() => resolver.Resolve(tokens, broken));
    }

    [Fact]
    public void TokenReferenceResolver_DetectsCycles()
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal)
        {
            ["a"] = "{b}",
            ["b"] = "{a}",
        };

        _ = TokenReferenceResolver.Resolve(map, out IReadOnlyList<string> errors);
        Assert.Contains(errors, error => error.Contains("Circular", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CssGenerator_EmitsNamespacedDeterministicOutput()
    {
        CssVariableGenerator generator = new();
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults();
        string first = generator.GenerateFromDesignTokens(tokens);
        string second = generator.GenerateFromDesignTokens(tokens);

        Assert.Equal(first, second);
        Assert.Contains(":root {", first, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-primary:", first, StringComparison.Ordinal);
        Assert.Contains("--color-accent:", first, StringComparison.Ordinal);
        Assert.Contains("--umbfy-space-4:", first, StringComparison.Ordinal);
        Assert.Contains("[data-umbfy-color-scheme=\"dark\"]", first, StringComparison.Ordinal);
        Assert.Contains("@media (prefers-reduced-motion: reduce)", first, StringComparison.Ordinal);
        Assert.Contains("@media (min-width:", first, StringComparison.Ordinal);
        Assert.True(first.IndexOf("--umbfy-color-accent:", StringComparison.Ordinal) <
                    first.IndexOf("--umbfy-space-4:", StringComparison.Ordinal));
    }

    [Fact]
    public void CssGenerator_RejectsUnsafeInjectionValues()
    {
        CssVariableGenerator generator = new();
        Dictionary<string, string> bad = new(StringComparer.Ordinal)
        {
            ["color.accent"] = "red; } body { background: url(x)",
        };

        Assert.Throws<InvalidOperationException>(() => generator.GenerateCssVariables(bad));
    }

    [Fact]
    public void ContrastDiagnostics_ReportsFindings()
    {
        IReadOnlyList<ContrastDiagnostics.Finding> findings =
            ContrastDiagnostics.Evaluate(DesignTokens.CreateNeutralDefaults());
        Assert.NotEmpty(findings);
        Assert.Contains(findings, f => f.ForegroundTokenId == DesignTokenIds.ColorTextPrimary);
    }

    [Fact]
    public void ComponentAppearance_TextSectionDefaultsRemainCompatible()
    {
        ComponentAppearanceSettings settings = ComponentAppearanceSettings.TextSectionDefaults;
        Assert.Equal(ComponentAppearanceSettings.DefaultSchemaId, settings.SchemaId);
        Assert.Equal(DesignTokenIds.Space6, settings.PaddingTokenId);
        Assert.Equal(ContainerWidthPreset.Standard, settings.ContainerWidth);
    }
}
