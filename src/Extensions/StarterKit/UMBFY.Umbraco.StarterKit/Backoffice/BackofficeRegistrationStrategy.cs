namespace UMBFY.Umbraco.StarterKit.Backoffice;

/// <summary>
/// Describes how Starter Kit registers itself in the Umbraco backoffice.
/// Design Studio UI belongs to later phases; SK-00 only ships the package entrypoint boundary.
/// </summary>
public sealed class BackofficeRegistrationStrategy
{
    public string BundleAlias => $"{StarterKitConstants.AliasPrefix}.Bundle";

    public string EntrypointAlias => $"{StarterKitConstants.AliasPrefix}.Entrypoint";

    public string StaticAssetsPath => StarterKitConstants.StaticAssetsPath;

    /// <summary>
    /// Future Design Studio section alias. Not registered in SK-00.
    /// </summary>
    public string FutureDesignStudioSectionAlias => $"{StarterKitConstants.AliasPrefix}.DesignStudio";
}
