namespace UMBFY.Umbraco.StarterKit.Core;

/// <summary>
/// Explicit schema version identifiers for Starter Kit configuration documents.
/// </summary>
public static class StarterKitSchemaVersions
{
    /// <summary>Design token document schema introduced in SK-00.</summary>
    public const string DesignTokens = "umbfy.starterkit.design-tokens/1";

    /// <summary>Theme configuration document schema introduced in SK-00.</summary>
    public const string ThemeConfiguration = "umbfy.starterkit.theme-configuration/1";

    /// <summary>Portable theme package schema introduced in SK-02 (import/export).</summary>
    public const string ThemePackage = "umbfy.starterkit.theme/1";

    /// <summary>Property editor value documents introduced in SK-03.</summary>
    public const string PropertyEditorValue = "umbfy.starterkit.property-editor-value/1";

    /// <summary>Package installation manifest schema introduced in SK-00.</summary>
    public const string InstallationManifest = "umbfy.starterkit.installation/1";

    /// <summary>Published theme asset manifest schema introduced in SK-04.</summary>
    public const string ThemeAssetManifest = "umbfy.starterkit.theme-asset-manifest/1";
}
