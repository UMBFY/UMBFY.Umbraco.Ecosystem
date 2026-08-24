namespace UMBFY.Umbraco.MediaOrder;

public sealed class MediaOrderModule : IMediaOrderModule
{
    public string PackageId => MediaOrderConstants.PackageId;

    public string AliasPrefix => MediaOrderConstants.AliasPrefix;

    public string StaticAssetsPath => MediaOrderConstants.StaticAssetsPath;
}
