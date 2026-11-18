namespace UMBFY.Umbraco.StarterKit;

/// <inheritdoc />
public sealed class StarterKitModule : IStarterKitModule
{
    public string PackageId => StarterKitConstants.PackageId;

    public string AliasPrefix => StarterKitConstants.AliasPrefix;

    public string StaticAssetsPath => StarterKitConstants.StaticAssetsPath;

    public string DefaultThemeId => StarterKitConstants.DefaultThemeId;
}
