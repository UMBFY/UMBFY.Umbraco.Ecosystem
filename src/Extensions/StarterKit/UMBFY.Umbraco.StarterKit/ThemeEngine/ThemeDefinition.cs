namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Registered theme: metadata plus validated configuration.
/// </summary>
public sealed record ThemeDefinition(
    ThemeMetadata Metadata,
    ThemeConfiguration Configuration);
