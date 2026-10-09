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

    /// <summary>Component content schema family introduced in SK-05.</summary>
    public const string TextSectionContent = "umbfy.content.text-section/1";

    /// <summary>Component settings schema family introduced in SK-05.</summary>
    public const string TextSectionSettings = "umbfy.appearance.component/1";

    /// <summary>Element Type / Block Grid schema installer family (SK-05 v1 … SK-07 production schema v4).</summary>
    public const string ComponentSchemaInstaller = "umbfy.starterkit.component-schema/4";

    /// <summary>Site configuration document schema introduced in SK-06.</summary>
    public const string SiteConfiguration = "umbfy.starterkit.site-configuration/1";

    /// <summary>Hero content schema introduced in SK-06.</summary>
    public const string HeroContent = "umbfy.content.hero/1";
}
