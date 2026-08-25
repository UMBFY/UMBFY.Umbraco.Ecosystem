namespace UMBFY.Umbraco.MediaOrder;

public interface IMediaOrderModule
{
    string PackageId { get; }

    string AliasPrefix { get; }

    string StaticAssetsPath { get; }
}
