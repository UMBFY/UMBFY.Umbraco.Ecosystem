using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Collaboration.HubRegistration;

public sealed class CollaborationUmbfyPackage : IUmbfyPackage
{
    public string Id => CollaborationConstants.PackageId;

    public string Name => "Collaboration";

    public string Description =>
        "Real-time presence, editing awareness, change notifications, and conflict prevention for the Umbraco backoffice.";

    public string Version => UmbfyPackageVersion.FromType(typeof(CollaborationUmbfyPackage));

    /// <summary>The UMBFY brand package icon (tools/package-icons), shown on the Hub's Packages page.</summary>
    public string? Icon => CollaborationConstants.StaticAssetsPath + "assets/package-icon.svg";

    public string? DocumentationUrl => "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
