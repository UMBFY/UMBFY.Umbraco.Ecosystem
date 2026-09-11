namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Immutable Hub-facing snapshot of a registered package.</summary>
public sealed class UmbfyPackageInfo
{
    public UmbfyPackageInfo(
        string id,
        string name,
        string description,
        string version,
        string? icon,
        string? documentationUrl,
        UmbfyPackageStatus status,
        UmbfyPackageCapabilities capabilities)
    {
        Id = UmbfyPackageId.RequireValid(id, nameof(id));
        Name = Ensure.NotEmpty(name, nameof(name));
        Description = Ensure.NotEmpty(description, nameof(description));
        Version = Ensure.NotEmpty(version, nameof(version));
        Icon = string.IsNullOrWhiteSpace(icon) ? null : icon.Trim();
        DocumentationUrl = UmbfyExternalUrl.NormalizeOrNull(documentationUrl);
        Status = status;
        Capabilities = capabilities;
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    public string Version { get; }

    public string? Icon { get; }

    public string? DocumentationUrl { get; }

    public UmbfyPackageStatus Status { get; }

    public UmbfyPackageCapabilities Capabilities { get; }

    public bool HasCapability(UmbfyPackageCapabilities capability) =>
        (Capabilities & capability) == capability;

    public static UmbfyPackageInfo From(IUmbfyPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return new UmbfyPackageInfo(
            package.Id,
            package.Name,
            package.Description,
            package.Version,
            package.Icon,
            package.DocumentationUrl,
            package.Status,
            package.Capabilities);
    }
}
