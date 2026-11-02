using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.EnvironmentManager.HubRegistration;

public sealed class EnvironmentManagerUmbfyPackage : IUmbfyPackage
{
    public string Id => EnvironmentManagerConstants.PackageId;

    public string Name => "Environment Manager";

    public string Description =>
        "Compare, plan, approve, promote, verify, and roll back Umbraco environments. ENV-01 provides secure read-only connectivity and health.";

    public string Version => UmbfyPackageVersion.FromType(typeof(EnvironmentManagerUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => "https://docs.umbfy.com/environment-manager/";

    public UmbfyPackageStatus Status => UmbfyPackageStatus.Active;

    public UmbfyPackageCapabilities Capabilities =>
        UmbfyPackageCapabilities.Documentation | UmbfyPackageCapabilities.Configuration;
}
