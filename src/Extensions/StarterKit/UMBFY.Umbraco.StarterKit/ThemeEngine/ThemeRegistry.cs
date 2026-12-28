using System.Collections.Concurrent;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// In-memory theme registry: immutable built-ins plus customer-managed overlays.
/// Database is the source of truth for managed configurations; this registry is the
/// runtime lookup surface and must not silently replace built-in registrations.
/// </summary>
public sealed class ThemeRegistry : IThemeRegistry
{
    private readonly ConcurrentDictionary<string, ThemeDefinition> _builtIn =
        new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, ThemeDefinition> _managed =
        new(StringComparer.Ordinal);

    private readonly ThemeConfigurationValidator _validator;

    public ThemeRegistry(ThemeConfigurationValidator validator)
    {
        _validator = validator;
    }

    public void Register(ThemeDefinition theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ValidateRegistration(theme);

        ThemeDefinition toStore = theme.Metadata.IsBuiltIn
            ? theme
            : theme with { Metadata = theme.Metadata with { IsBuiltIn = true } };

        // Startup/built-in registration is deterministic and never overwritten.
        if (!_builtIn.TryAdd(toStore.Metadata.Id, toStore with
            {
                Metadata = toStore.Metadata with { IsBuiltIn = true },
            }))
        {
            throw new InvalidOperationException($"Theme '{theme.Metadata.Id}' is already registered.");
        }

        // Ensure managed overlay cannot shadow a freshly registered built-in.
        _managed.TryRemove(theme.Metadata.Id, out _);
    }

    /// <summary>
    /// Upserts a customer-managed theme. Never replaces a built-in registration.
    /// </summary>
    public void UpsertManaged(ThemeDefinition theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        ValidateRegistration(theme);

        if (_builtIn.ContainsKey(theme.Metadata.Id) || theme.Metadata.IsBuiltIn)
        {
            throw new InvalidOperationException(
                $"Built-in theme '{theme.Metadata.Id}' cannot be replaced by a managed registration.");
        }

        ThemeDefinition managed = theme with
        {
            Metadata = theme.Metadata with { IsBuiltIn = false },
        };
        _managed[managed.Metadata.Id] = managed;
    }

    public bool TryGet(string themeId, out ThemeDefinition? theme)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        if (_builtIn.TryGetValue(themeId, out ThemeDefinition? builtIn))
        {
            theme = builtIn;
            return true;
        }

        if (_managed.TryGetValue(themeId, out ThemeDefinition? managed))
        {
            theme = managed;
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

    public IReadOnlyCollection<ThemeDefinition> GetAll()
    {
        Dictionary<string, ThemeDefinition> map = new(StringComparer.Ordinal);
        foreach (ThemeDefinition theme in _builtIn.Values)
        {
            map[theme.Metadata.Id] = theme;
        }

        foreach (ThemeDefinition theme in _managed.Values)
        {
            map.TryAdd(theme.Metadata.Id, theme);
        }

        return map.Values.OrderBy(theme => theme.Metadata.Id, StringComparer.Ordinal).ToArray();
    }

    private void ValidateRegistration(ThemeDefinition theme)
    {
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
    }
}
