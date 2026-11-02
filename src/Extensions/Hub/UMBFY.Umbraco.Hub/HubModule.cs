namespace UMBFY.Umbraco.Hub;

public sealed class HubModule : IHubModule
{
    public string PackageId => HubConstants.PackageId;

    public string AliasPrefix => HubConstants.AliasPrefix;

    public string StaticAssetsPath => HubConstants.StaticAssetsPath;
}
