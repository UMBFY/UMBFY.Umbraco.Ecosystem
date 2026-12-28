namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Built-in neutral theme used for foundation testing.
/// </summary>
public sealed class NeutralTestTheme : IThemeProvider
{
    public IEnumerable<ThemeDefinition> GetThemes()
    {
        yield return new ThemeDefinition(
            ThemeMetadata.Neutral,
            ThemeConfiguration.CreateNeutral());
    }

    public static ThemeDefinition Create() =>
        new(ThemeMetadata.Neutral, ThemeConfiguration.CreateNeutral());
}
