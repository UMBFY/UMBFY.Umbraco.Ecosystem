using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentStudio.HubRegistration;

public sealed class ContentStudioUmbfyPackage : IUmbfyPackage
{
    public string Id => ContentStudioConstants.PackageId;

    public string Name => ContentStudioConstants.PackageName;

    public string Description =>
        "Understand your site's content structure: inventory, document types, property editors and Block Grid capabilities. Health scoring and AI drafting follow later.";

    public string Version => UmbfyPackageVersion.FromType(typeof(ContentStudioUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Licensing;
}
