namespace UMBFY.Umbraco.Collaboration;

public interface ICollaborationModule
{
    string PackageId { get; }

    string AliasPrefix { get; }

    string StaticAssetsPath { get; }
}
