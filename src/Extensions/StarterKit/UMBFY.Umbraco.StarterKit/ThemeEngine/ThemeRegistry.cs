using System.Collections.Concurrent;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// In-memory theme registry with duplicate-id protection.
/// </summary>
public sealed class ThemeRegistry : IThemeRegistry
{
    private readonly ConcurrentDictionary<string, ThemeDefinition> _themes =
        new(StringComparer.Ordinal);

    private readonly ThemeConfigurationValidator _validator;

    public ThemeRegistry(ThemeConfigurationValidator validator)
    {
        _validator = validator;
    }

    public void Register(ThemeDefinition theme)
    {
        ArgumentNullException.ThrowIfNull(theme);

        if (string.IsNullOrWhiteSpace(theme.Metadata.Id))
        {
            throw new ArgumentException("Theme id must not be empty.", nameof(theme));
        }

        if (!string.Equals(theme.Metadata.Id, theme.Configuration.ThemeId, StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Theme metadata id '{theme.Metadata.Id}' does not match configuration ThemeId '{theme.Configuration.ThemeId}'.",
                nameof(theme));
        }

        ThemeConfigurationValidationResult validation = _validator.Validate(theme.Configuration);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Theme '{theme.Metadata.Id}' failed validation: {string.Join("; ", validation.Errors)}");
        }

        if (!_themes.TryAdd(theme.Metadata.Id, theme))
        {
            throw new InvalidOperationException($"Theme '{theme.Metadata.Id}' is already registered.");
        }
    }

    public bool TryGet(string themeId, out ThemeDefinition? theme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        if (_themes.TryGetValue(themeId, out ThemeDefinition? found))
        {
            theme = found;
            return true;
        }

        theme = null;
        return false;
    }

    public ThemeDefinition GetRequired(string themeId)
    {
        if (!TryGet(themeId, out ThemeDefinition? theme) || theme is null)
        {
            throw new KeyNotFoundException($"Theme '{themeId}' is not registered.");
        }

        return theme;
    }

    public IReadOnlyCollection<ThemeDefinition> GetAll() =>
        _themes.Values.OrderBy(theme => theme.Metadata.Id, StringComparer.Ordinal).ToArray();
}
