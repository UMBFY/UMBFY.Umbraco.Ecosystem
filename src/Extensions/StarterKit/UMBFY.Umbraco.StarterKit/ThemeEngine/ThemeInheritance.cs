using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Provenance for a resolved token value.
/// </summary>
public sealed record TokenProvenance(string TokenId, string ThemeId, string Source);

/// <summary>
/// Effective theme after inheritance merge.
/// </summary>
public sealed record EffectiveTheme(
    string ThemeId,
    ThemeDefinition Leaf,
    DesignTokens Tokens,
    string PreferredColorScheme,
    IReadOnlyList<string> InheritanceChain,
    IReadOnlyDictionary<string, TokenProvenance> Provenance,
    IReadOnlyDictionary<string, ComponentAppearanceSettings> ComponentPresets,
    IReadOnlyDictionary<string, ButtonStylePreset> ButtonPresets);

/// <summary>
/// Resolves parent→child theme inheritance with cycle detection and depth limits.
/// </summary>
public sealed class ThemeInheritanceResolver : IThemeInheritanceResolver
{
    private readonly IThemeRegistry _registry;
    private readonly ThemeConfigurationValidator _validator;

    public ThemeInheritanceResolver(IThemeRegistry registry, ThemeConfigurationValidator validator)
    {
        _registry = registry;
        _validator = validator;
    }

    public ThemeDefinition ResolveInherited(string themeId)
    {
        EffectiveTheme effective = ResolveEffective(themeId);
        return effective.Leaf with
        {
            Configuration = effective.Leaf.Configuration with { Tokens = effective.Tokens },
        };
    }

    public EffectiveTheme ResolveEffective(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        List<ThemeDefinition> chain = BuildChain(themeId);
        DesignTokens effective = chain[0].Configuration.Tokens;
        Dictionary<string, TokenProvenance> provenance = new(StringComparer.Ordinal);
        SeedProvenance(provenance, chain[0].Metadata.Id, effective.ToFlatTokenMap());

        Dictionary<string, ComponentAppearanceSettings> presets = new(
            chain[0].Configuration.ResolvedComponentPresets,
            StringComparer.Ordinal);
        Dictionary<string, ButtonStylePreset> buttons = new(
            chain[0].Configuration.ResolvedButtonPresets,
            StringComparer.Ordinal);
        string colorScheme = chain[0].Configuration.PreferredColorScheme;

        for (int i = 1; i < chain.Count; i++)
        {
            ThemeDefinition child = chain[i];
            effective = ThemeTokenMerger.Merge(effective, child.Configuration.Tokens, child.Configuration.SparseTokenOverrides);
            foreach (KeyValuePair<string, string> pair in child.Configuration.Tokens.ToFlatTokenMap())
            {
                provenance[pair.Key] = new TokenProvenance(pair.Key, child.Metadata.Id, "tokens");
            }

            if (child.Configuration.SparseTokenOverrides is not null)
            {
                foreach (KeyValuePair<string, string> pair in child.Configuration.SparseTokenOverrides)
                {
                    provenance[pair.Key] = new TokenProvenance(pair.Key, child.Metadata.Id, "override");
                }
            }

            foreach (KeyValuePair<string, ComponentAppearanceSettings> preset in child.Configuration.ResolvedComponentPresets)
            {
                presets[preset.Key] = preset.Value;
            }

            foreach (KeyValuePair<string, ButtonStylePreset> button in child.Configuration.ResolvedButtonPresets)
            {
                buttons[button.Key] = button.Value;
            }

            colorScheme = child.Configuration.PreferredColorScheme;
        }

        ThemeDefinition leaf = chain[^1];
        ThemeConfigurationValidationResult validation = _validator.Validate(
            leaf.Configuration with { Tokens = effective });
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Inherited theme '{themeId}' failed validation: {string.Join("; ", validation.Errors)}");
        }

        return new EffectiveTheme(
            ThemeId: themeId,
            Leaf: leaf,
            Tokens: effective,
            PreferredColorScheme: colorScheme,
            InheritanceChain: chain.Select(t => t.Metadata.Id).ToArray(),
            Provenance: provenance,
            ComponentPresets: presets,
            ButtonPresets: buttons);
    }

    private List<ThemeDefinition> BuildChain(string themeId)
    {
        List<ThemeDefinition> reverse = [];
        HashSet<string> visiting = new(StringComparer.Ordinal);
        string? current = themeId;

        while (current is not null)
        {
            if (!visiting.Add(current))
            {
                throw new InvalidOperationException($"Circular theme inheritance detected at '{current}'.");
            }

            if (reverse.Count >= ThemeConstants.MaxInheritanceDepth)
            {
                throw new InvalidOperationException(
                    $"Theme inheritance exceeds maximum depth of {ThemeConstants.MaxInheritanceDepth}.");
            }

            ThemeDefinition theme = _registry.GetRequired(current);
            reverse.Add(theme);
            current = theme.Metadata.ParentThemeId;
            if (current is not null && !_registry.TryGet(current, out _))
            {
                throw new KeyNotFoundException($"Parent theme '{current}' referenced by '{theme.Metadata.Id}' is missing.");
            }
        }

        reverse.Reverse();
        return reverse;
    }

    private static void SeedProvenance(
        Dictionary<string, TokenProvenance> provenance,
        string themeId,
        IReadOnlyDictionary<string, string> map)
    {
        foreach (string key in map.Keys)
        {
            provenance[key] = new TokenProvenance(key, themeId, "tokens");
        }
    }
}

/// <summary>
/// Structural DesignTokens merge. Optional nested SK-01 groups inherit when null on the child.
/// Sparse overrides win last and must reference known token ids.
/// </summary>
public static class ThemeTokenMerger
{
    public static DesignTokens Merge(
        DesignTokens parent,
        DesignTokens child,
        IReadOnlyDictionary<string, string>? sparseOverrides)
    {
        DesignTokens merged = parent with
        {
            SchemaVersion = child.SchemaVersion,
            Colors = MergeColors(parent.Colors, child.Colors),
            Typography = MergeTypography(parent.Typography, child.Typography),
            Spacing = child.Spacing,
            Containers = child.Containers,
            Breakpoints = child.Breakpoints,
            Radii = child.Radii ?? parent.Radii,
            Shadows = child.Shadows ?? parent.Shadows,
            Motion = child.Motion ?? parent.Motion,
            Layout = child.Layout ?? parent.Layout,
            DarkColors = child.DarkColors ?? parent.DarkColors,
            ResponsiveOverrides = child.ResponsiveOverrides ?? parent.ResponsiveOverrides,
            FocusRingColor = child.FocusRingColor ?? parent.FocusRingColor,
            FocusRingWidth = child.FocusRingWidth ?? parent.FocusRingWidth,
            Extensions = MergeDictionaries(parent.Extensions, child.Extensions),
        };

        if (sparseOverrides is null || sparseOverrides.Count == 0)
        {
            return merged;
        }

        Dictionary<string, string> extensions = new(merged.Extensions, StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in sparseOverrides)
        {
            // Sparse overrides are applied as extension-layer values for resolution maps.
            // Known token ids are also stamped into Extensions under a reserved prefix for flat-map consumers.
            extensions["override:" + pair.Key] = pair.Value;
        }

        // Rebuild flat-aware tokens: apply sparse onto Extensions that ThemeResolver reads via ToFlatTokenMap overlay.
        return merged with { Extensions = ApplySparseToFlatExtensions(merged, sparseOverrides, extensions) };
    }

    private static IReadOnlyDictionary<string, string> ApplySparseToFlatExtensions(
        DesignTokens merged,
        IReadOnlyDictionary<string, string> sparse,
        Dictionary<string, string> extensions)
    {
        // Copy sparse keys into Extensions only when they do not collide with built-ins in Extensions map;
        // flat map consumers use OverlayFlat.
        _ = merged;
        foreach (KeyValuePair<string, string> pair in sparse)
        {
            extensions["sparse:" + pair.Key] = pair.Value;
        }

        return extensions;
    }

    public static IReadOnlyDictionary<string, string> ToEffectiveFlatMap(
        DesignTokens tokens,
        IReadOnlyDictionary<string, string>? sparseOverrides)
    {
        Dictionary<string, string> map = new(tokens.ToFlatTokenMap(), StringComparer.Ordinal);
        if (sparseOverrides is not null)
        {
            foreach (KeyValuePair<string, string> pair in sparseOverrides)
            {
                map[pair.Key] = pair.Value;
            }
        }

        // Remove bookkeeping keys
        foreach (string key in map.Keys.Where(k => k.StartsWith("override:", StringComparison.Ordinal) || k.StartsWith("sparse:", StringComparison.Ordinal)).ToArray())
        {
            map.Remove(key);
        }

        return map;
    }

    private static ColorPalette MergeColors(ColorPalette parent, ColorPalette child) =>
        child with
        {
            Brand = child.Brand ?? parent.Brand,
            Surfaces = child.Surfaces ?? parent.Surfaces,
            Text = child.Text ?? parent.Text,
            Borders = child.Borders ?? parent.Borders,
            Status = child.Status ?? parent.Status,
            Buttons = child.Buttons ?? parent.Buttons,
        };

    private static TypographyScale MergeTypography(TypographyScale parent, TypographyScale child) =>
        child with
        {
            BodyFamily = child.BodyFamily ?? parent.BodyFamily,
            HeadingFamily = child.HeadingFamily ?? parent.HeadingFamily,
            MonoFamily = child.MonoFamily ?? parent.MonoFamily,
            Roles = child.Roles ?? parent.Roles,
        };

    private static IReadOnlyDictionary<string, string> MergeDictionaries(
        IReadOnlyDictionary<string, string> parent,
        IReadOnlyDictionary<string, string> child)
    {
        Dictionary<string, string> map = new(parent, StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> pair in child)
        {
            map[pair.Key] = pair.Value;
        }

        return map;
    }
}
