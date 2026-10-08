namespace UMBFY.Umbraco.EnvironmentManager;

public interface IEnvironmentManagerModule
{
    string PackageId { get; }
    string AliasPrefix { get; }
    string StaticAssetsPath { get; }
    string Version { get; }
}
