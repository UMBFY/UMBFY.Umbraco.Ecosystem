namespace UMBFY.Umbraco.ContentGuard;

public static class ContentGuardConstants
{
    public const string PackageId = "UMBFY.Umbraco.ContentGuard";
    public const string PackageTitle = "UMBFY Content Guard for Umbraco";
    public const string AliasPrefix = "UMBFY.ContentGuard.";
    public const string StaticAssetsPath = "/App_Plugins/UMBFY.ContentGuard/";
    public const string OptionsSectionName = "UMBFY:ContentGuard";

    /// <summary>Dedicated Content Guard invalidation hub (not Collaboration).</summary>
    public const string HubPath = "/umbraco/contentGuardHub";

    public const string InvalidationMethodName = "ContentGuardChanged";
}
