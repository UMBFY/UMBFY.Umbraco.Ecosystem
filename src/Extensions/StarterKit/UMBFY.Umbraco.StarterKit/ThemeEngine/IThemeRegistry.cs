namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Deterministic theme registration and lookup.
/// </summary>
public interface IThemeRegistry
{
    /// <summary>Registers a built-in theme. Duplicate ids throw.</summary>
    void Register(ThemeDefinition theme);

    /// <summary>
    /// Upserts a customer-managed theme overlay. Must not replace built-ins.
    /// </summary>
    void UpsertManaged(ThemeDefinition theme);

    bool TryGet(string themeId, out ThemeDefinition? theme);

    ThemeDefinition GetRequired(string themeId);

    IReadOnlyCollection<ThemeDefinition> GetAll();
}
