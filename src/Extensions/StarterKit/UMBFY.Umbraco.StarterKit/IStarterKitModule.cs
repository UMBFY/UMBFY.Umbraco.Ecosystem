namespace UMBFY.Umbraco.StarterKit;

/// <summary>
/// Package identity surface exposed to hosts and clean-install validation.
/// </summary>
public interface IStarterKitModule
{
    string PackageId { get; }

    string AliasPrefix { get; }

    string StaticAssetsPath { get; }

    string DefaultThemeId { get; }
}
