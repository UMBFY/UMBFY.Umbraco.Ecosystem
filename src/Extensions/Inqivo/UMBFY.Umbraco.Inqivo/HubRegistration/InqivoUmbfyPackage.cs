using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Inqivo.HubRegistration;

/// <summary>Discoverable package identity for the shared UMBFY registry.</summary>
public sealed class InqivoUmbfyPackage : IUmbfyPackage
{
    public string Id => InqivoConstants.PackageId;

    public string Name => InqivoConstants.PackageName;

    public string Description => "Foundation preview for native forms, submission automation and lead management. Runtime features are not available yet.";

    public string Version => UmbfyPackageVersion.FromType(typeof(InqivoUmbfyPackage));

    public string? Icon => null;

    public string? DocumentationUrl => null;

    // A registration-only preview must not advertise an operational forms product.
    public UmbfyPackageStatus Status => UmbfyPackageStatus.Warning;

    public UmbfyPackageCapabilities Capabilities => UmbfyPackageCapabilities.None;
}
