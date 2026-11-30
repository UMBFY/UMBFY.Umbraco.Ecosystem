using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentStudio.HubRegistration;

public sealed class ContentStudioUmbfyPackage : IUmbfyPackage
{
    public string Id => ContentStudioConstants.PackageId;

    public string Name => ContentStudioConstants.PackageName;

    public string Description =>
        "Understand and improve your site's content. This release installs the foundation; content inventory, health and SEO scoring follow.";

    public string Version => UmbfyPackageVersion.FromType(typeof(ContentStudioUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation;
}
