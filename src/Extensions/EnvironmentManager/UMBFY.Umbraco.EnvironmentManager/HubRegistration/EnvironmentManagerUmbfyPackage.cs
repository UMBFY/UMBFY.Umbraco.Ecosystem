using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.EnvironmentManager.HubRegistration;

public sealed class EnvironmentManagerUmbfyPackage : IUmbfyPackage
{
    public string Id => EnvironmentManagerConstants.PackageId;

    public string Name => "Environment Manager";

    public string Description =>
        "Compare, plan, approve, promote, verify and roll back changes between Umbraco environments.";

    public string Version => UmbfyPackageVersion.FromType(typeof(EnvironmentManagerUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/environment-manager/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities =>
        UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
