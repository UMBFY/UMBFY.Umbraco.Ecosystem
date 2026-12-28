namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Stable identifiers and limits for the Theme Engine (SK-02).
/// </summary>
public static class ThemeConstants
{
    public const string ThemesTableName = "umbfyStarterKitTheme";
    public const string RevisionsTableName = "umbfyStarterKitThemeRevision";
    public const string ActivationsTableName = "umbfyStarterKitThemeActivation";

    public const string DefaultSiteScopeId = "site:default";
    public const int MaxInheritanceDepth = 8;
    public const int MaxImportBytes = 512 * 1024;
    public const int MaxRevisionRetention = 100;

    public const string ThemeCategoryBase = "base";
    public const string ThemeCategoryCustomer = "customer";
    public const string ThemeCategoryBuiltIn = "built-in";

    public const string CacheKeyPrefix = "umbfy:starterkit:theme:";
}
