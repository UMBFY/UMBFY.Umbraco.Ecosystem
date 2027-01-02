using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentGuard.HubRegistration;

public sealed class ContentGuardUmbfyPackage : IUmbfyPackage
{
    public string Id => ContentGuardConstants.PackageId;

    public string Name => "Content Guard";

    public string Description =>
        "Protect and understand your Umbraco content with Where Used, Safe Delete, Publish Guard, Content Health, and impact analysis.";

    public string Version => UmbfyPackageVersion.FromType(typeof(ContentGuardUmbfyPackage));

    /// <summary>The UMBFY brand package icon (tools/package-icons), shown on the Hub's Packages page.</summary>
    public string? Icon => ContentGuardConstants.StaticAssetsPath + "assets/package-icon.svg";

    public string? DocumentationUrl => "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
