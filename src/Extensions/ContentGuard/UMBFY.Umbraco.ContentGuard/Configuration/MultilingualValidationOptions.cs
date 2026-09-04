namespace UMBFY.Umbraco.ContentGuard.Configuration;

/// <summary>
/// Culture/variant dependency integrity checks. Disabling this does not disable Publish Guard or Content Health.
/// </summary>
public sealed class MultilingualValidationOptions
{
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// When true, walk Umbraco language FallbackIsoCode chains for missing target cultures.
    /// Does not invent a custom fallback system.
    /// </summary>
    public bool RespectLanguageFallback { get; init; } = true;
}
