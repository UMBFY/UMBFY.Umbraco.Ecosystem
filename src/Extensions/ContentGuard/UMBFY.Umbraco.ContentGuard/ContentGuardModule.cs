namespace UMBFY.Umbraco.ContentGuard;

public sealed class ContentGuardModule : IContentGuardModule
{
    public string PackageId => ContentGuardConstants.PackageId;

    public string AliasPrefix => ContentGuardConstants.AliasPrefix;

    public string StaticAssetsPath => ContentGuardConstants.StaticAssetsPath;
}
