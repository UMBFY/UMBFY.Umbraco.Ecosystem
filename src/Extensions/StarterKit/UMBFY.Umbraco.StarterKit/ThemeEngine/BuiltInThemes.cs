using System.Collections.Concurrent;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// The code-defined themes (Neutral plus the four brand themes). Websites are designed with Theme nodes
/// (Theme Designer); a built-in theme is only the fallback for a page without one, chosen by the website's
/// "Fallback Style". Read-only: nothing is stored, published or activated (0.69 retired the theme store).
/// </summary>
public interface IBuiltInThemes
{
    /// <summary>Every built-in theme, ordered by id.</summary>
    IReadOnlyList<ThemeDefinition> All { get; }

    /// <summary>The effective (inherited) theme for <paramref name="themeId"/>, or the default theme when unknown.</summary>
    EffectiveTheme Resolve(string? themeId);

    bool Exists(string? themeId);
}

public sealed class BuiltInThemes : IBuiltInThemes
{
    private readonly IThemeRegistry _registry;
    private readonly IThemeInheritanceResolver _inheritance;
    private readonly ConcurrentDictionary<string, EffectiveTheme> _resolved = new(StringComparer.Ordinal);

    public BuiltInThemes(IThemeRegistry registry, IThemeInheritanceResolver inheritance)
    {
        _registry = registry;
        _inheritance = inheritance;
    }

    public IReadOnlyList<ThemeDefinition> All =>
        _registry.GetAll().OrderBy(t => t.Metadata.Id, StringComparer.Ordinal).ToArray();

    public bool Exists(string? themeId) =>
        !string.IsNullOrWhiteSpace(themeId) && _registry.TryGet(themeId.Trim(), out _);

    public EffectiveTheme Resolve(string? themeId)
    {
        string id = Exists(themeId) ? themeId!.Trim() : StarterKitConstants.DefaultThemeId;
        return _resolved.GetOrAdd(id, key => _inheritance.ResolveEffective(key));
    }
}
