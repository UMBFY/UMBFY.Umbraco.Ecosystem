namespace UMBFY.Umbraco.ContentStudio;

public static class ContentStudioConstants
{
    public const string PackageId = "UMBFY.Umbraco.ContentStudio";
    public const string PackageName = "Content Studio";
    public const string PackageTitle = "Content Studio for Umbraco";
    public const string AliasPrefix = "Umbfy.ContentStudio";

    /// <summary>
    /// Backoffice section alias. Must match <c>CONTENT_STUDIO_SECTION_ALIAS</c> in Client/src/constants.ts.
    /// </summary>
    public const string SectionAlias = AliasPrefix + ".Section";

    public const string StaticAssetsPath = "/App_Plugins/UMBFY.ContentStudio/";
    public const string ApiGroupName = "UMBFY Content Studio";
}
