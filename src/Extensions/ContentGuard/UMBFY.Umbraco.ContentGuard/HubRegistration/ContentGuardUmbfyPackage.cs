using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentGuard.HubRegistration;

public sealed class ContentGuardUmbfyPackage : IUmbfyPackage
{
    public string Id => ContentGuardConstants.PackageId;

    public string Name => "Content Guard";

    public string Description =>
        "Protect and understand your Umbraco content with Where Used, Safe Delete, Publish Guard, Content Health, and impact analysis.";

    public string Version => UmbfyPackageVersion.FromType(typeof(ContentGuardUmbfyPackage));

    public string? Icon => ContentGuardConstants.StaticAssetsPath + "assets/umbfy-content-guard-icon.png";

    public string? DocumentationUrl => "https://docs.umbfy.com/content-guard/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
