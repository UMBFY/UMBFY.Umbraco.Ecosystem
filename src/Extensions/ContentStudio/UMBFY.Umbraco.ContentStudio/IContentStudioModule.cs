namespace UMBFY.Umbraco.ContentStudio;

public interface IContentStudioModule
{
    string PackageId { get; }
    string AliasPrefix { get; }
    string StaticAssetsPath { get; }

    /// <summary>Installed package version (informational, without build metadata).</summary>
    string Version { get; }
}
