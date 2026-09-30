namespace UMBFY.Umbraco.EnvironmentManager;

public sealed class EnvironmentManagerModule : IEnvironmentManagerModule
{
    public string PackageId => EnvironmentManagerConstants.PackageId;
    public string AliasPrefix => EnvironmentManagerConstants.AliasPrefix;
    public string StaticAssetsPath => EnvironmentManagerConstants.StaticAssetsPath;
}
