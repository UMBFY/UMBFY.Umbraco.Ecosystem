using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.SiteTransfer.HubRegistration;

public sealed class SiteTransferUmbfyPackage : IUmbfyPackage
{
    public string Id => SiteTransferConstants.PackageId;

    public string Name => "Site Transfer";

    public string Description =>
        "Push and pull schema, content and media between your Umbraco sites.";

    public string Version => UmbfyPackageVersion.FromType(typeof(SiteTransferUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities =>
        UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
