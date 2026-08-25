namespace UMBFY.Umbraco.Collaboration;

public sealed class CollaborationModule : ICollaborationModule
{
    public string PackageId => CollaborationConstants.PackageId;

    public string AliasPrefix => CollaborationConstants.AliasPrefix;

    public string StaticAssetsPath => CollaborationConstants.StaticAssetsPath;
}
