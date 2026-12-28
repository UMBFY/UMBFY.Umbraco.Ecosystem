using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentStudio;

public sealed class ContentStudioModule : IContentStudioModule
{
    public string PackageId => ContentStudioConstants.PackageId;
    public string AliasPrefix => ContentStudioConstants.AliasPrefix;
    public string StaticAssetsPath => ContentStudioConstants.StaticAssetsPath;
    public string Version { get; } = UmbfyPackageVersion.FromType(typeof(ContentStudioModule));
}
