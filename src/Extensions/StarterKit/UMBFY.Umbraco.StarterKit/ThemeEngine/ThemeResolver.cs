using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves the configured active theme and its design tokens.
/// </summary>
public sealed class ThemeResolver : IThemeResolver
{
    private readonly IThemeRegistry _registry;
    private readonly IOptions<StarterKitOptions> _options;

    public ThemeResolver(IThemeRegistry registry, IOptions<StarterKitOptions> options)
    {
        _registry = registry;
        _options = options;
    }

    public ThemeDefinition ResolveActiveTheme() =>
        ResolveTheme(_options.Value.ActiveThemeId);

    public ThemeDefinition ResolveTheme(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        return _registry.GetRequired(themeId);
    }

    public DesignTokens ResolveTokens(string? themeId = null)
    {
        ThemeDefinition theme = themeId is null
            ? ResolveActiveTheme()
            : ResolveTheme(themeId);
        return theme.Configuration.Tokens;
    }

    public string? TryGetTokenValue(string tokenId, string? themeId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(tokenId);
        DesignTokens tokens = ResolveTokens(themeId);
        return tokens.ToFlatTokenMap().TryGetValue(tokenId, out string? value) ? value : null;
    }
}
