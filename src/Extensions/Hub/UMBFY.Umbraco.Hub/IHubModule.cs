namespace UMBFY.Umbraco.Hub;

public interface IHubModule
{
    string PackageId { get; }

    string AliasPrefix { get; }

    string StaticAssetsPath { get; }
}
