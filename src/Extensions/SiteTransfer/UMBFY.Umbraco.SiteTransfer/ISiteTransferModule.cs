namespace UMBFY.Umbraco.SiteTransfer;

public interface ISiteTransferModule
{
    string PackageId { get; }
    string AliasPrefix { get; }
    string StaticAssetsPath { get; }
    string Version { get; }
}
