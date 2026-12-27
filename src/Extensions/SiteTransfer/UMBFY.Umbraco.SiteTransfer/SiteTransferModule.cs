namespace UMBFY.Umbraco.SiteTransfer;

public sealed class SiteTransferModule : ISiteTransferModule
{
    public string PackageId => SiteTransferConstants.PackageId;
    public string AliasPrefix => SiteTransferConstants.AliasPrefix;
    public string StaticAssetsPath => SiteTransferConstants.StaticAssetsPath;
    public string Version => typeof(SiteTransferModule).Assembly.GetName().Version?.ToString(3) ?? "0.2.0";
}
