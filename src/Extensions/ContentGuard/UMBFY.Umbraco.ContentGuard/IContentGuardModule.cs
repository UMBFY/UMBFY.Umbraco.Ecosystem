namespace UMBFY.Umbraco.ContentGuard;

public interface IContentGuardModule
{
    string PackageId { get; }

    string AliasPrefix { get; }

    string StaticAssetsPath { get; }
}
