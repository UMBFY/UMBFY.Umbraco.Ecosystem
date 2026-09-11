using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Collaboration.HubRegistration;

public sealed class CollaborationUmbfyPackage : IUmbfyPackage
{
    public string Id => CollaborationConstants.PackageId;

    public string Name => "Collaboration";

    public string Description =>
        "Real-time presence, editing awareness, change notifications, and conflict prevention for the Umbraco backoffice.";

    public string Version => UmbfyPackageVersion.FromType(typeof(CollaborationUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/collaboration/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
