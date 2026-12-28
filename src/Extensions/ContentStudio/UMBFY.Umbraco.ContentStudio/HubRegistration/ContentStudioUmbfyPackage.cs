using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentStudio.HubRegistration;

public sealed class ContentStudioUmbfyPackage : IUmbfyPackage
{
    public string Id => ContentStudioConstants.PackageId;

    public string Name => ContentStudioConstants.PackageName;

    public string Description =>
        "Create, improve and translate pages with the AI service you choose, and see which pages need work.";

    public string Version => UmbfyPackageVersion.FromType(typeof(ContentStudioUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://www.umbfy.com";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Licensing;
}
