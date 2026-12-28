using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves website color-scheme policy (not visitor OS preference on the server).
/// For <c>system</c>, emits CSS that lets the browser honor prefers-color-scheme.
/// </summary>
public sealed class ThemeColorSchemeResolver : IThemeVariantSelector
{
    private readonly IThemeRegistry _registry;
    private readonly ICssGenerator _cssGenerator;

    public ThemeColorSchemeResolver(IThemeRegistry registry, ICssGenerator cssGenerator)
    {
        _registry = registry;
        _cssGenerator = cssGenerator;
    }

    public ThemeDefinition SelectVariant(string themeId, string colorScheme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(colorScheme);
        ThemeDefinition theme = _registry.GetRequired(themeId);
        string normalized = Normalize(colorScheme);
        if (!theme.Configuration.ResolvedAvailableColorSchemes.Contains(normalized, StringComparer.Ordinal))
        {
            throw new InvalidOperationException(
                $"Color scheme '{colorScheme}' is not available on theme '{themeId}'.");
        }

        // Server never invents visitor OS preference; system returns the theme unchanged
        // so CSS can apply prefers-color-scheme at the browser.
        return theme with
        {
            Configuration = theme.Configuration with { PreferredColorScheme = normalized },
        };
    }

    public string ResolvePolicy(ThemeConfiguration configuration, string? requestedScheme = null)
    {
        string policy = requestedScheme is null
            ? configuration.PreferredColorScheme
            : Normalize(requestedScheme);

        if (policy is not (
            ThemeConfiguration.ColorSchemeLight or
            ThemeConfiguration.ColorSchemeDark or
            ThemeConfiguration.ColorSchemeSystem))
        {
            return configuration.PreferredColorScheme;
        }

        if (!configuration.ResolvedAvailableColorSchemes.Contains(policy, StringComparer.Ordinal))
        {
            return configuration.ResolvedDefaultColorSchemeFallback();
        }

        return policy;
    }

    /// <summary>
    /// Generates CSS for the configured policy. System mode includes prefers-color-scheme media.
    /// </summary>
    public string GenerateColorSchemeCss(DesignTokens tokens, string policy)
    {
        string normalized = Normalize(policy);
        return normalized switch
        {
            ThemeConfiguration.ColorSchemeLight =>
                "/* umbfy color-scheme policy: light */\n:root { color-scheme: light; }\n" +
                _cssGenerator.GenerateCssVariables(tokens.ToFlatTokenMap()),
            ThemeConfiguration.ColorSchemeDark =>
                "/* umbfy color-scheme policy: dark */\n:root { color-scheme: dark; }\n" +
                _cssGenerator.GenerateFromDesignTokens(tokens),
            // system: browser resolves prefers-color-scheme; server does not infer visitor OS.
            _ =>
                "/* umbfy color-scheme policy: system */\n:root { color-scheme: light dark; }\n" +
                _cssGenerator.GenerateFromDesignTokens(tokens),
        };
    }

    private static string Normalize(string colorScheme) => colorScheme.Trim().ToLowerInvariant();
}

internal static class ThemeConfigurationColorSchemeExtensions
{
    public static string ResolvedDefaultColorSchemeFallback(this ThemeConfiguration configuration) =>
        configuration.PreferredColorScheme is ThemeConfiguration.ColorSchemeLight
            or ThemeConfiguration.ColorSchemeDark
            or ThemeConfiguration.ColorSchemeSystem
            ? configuration.PreferredColorScheme
            : ThemeConfiguration.ColorSchemeLight;
}
