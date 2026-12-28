using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves the configured active theme and its design tokens, including inheritance.
/// </summary>
public sealed class ThemeResolver : IThemeResolver
{
    private readonly IThemeRegistry _registry;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly IThemeInheritanceResolver _inheritance;

    public ThemeResolver(
        IThemeRegistry registry,
        IOptions<StarterKitOptions> options,
        IThemeInheritanceResolver inheritance)
    {
        _registry = registry;
        _options = options;
        _inheritance = inheritance;
    }

    public ThemeDefinition ResolveActiveTheme() =>
        ResolveTheme(_options.Value.ActiveThemeId);

    public ThemeDefinition ResolveTheme(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        return _inheritance.ResolveInherited(themeId);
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
        string id = themeId ?? _options.Value.ActiveThemeId;
        EffectiveTheme effective = _inheritance.ResolveEffective(id);
        IReadOnlyDictionary<string, string> map = ThemeTokenMerger.ToEffectiveFlatMap(
            effective.Tokens,
            effective.Leaf.Configuration.SparseTokenOverrides);
        return map.TryGetValue(tokenId, out string? value) ? value : null;
    }
}
