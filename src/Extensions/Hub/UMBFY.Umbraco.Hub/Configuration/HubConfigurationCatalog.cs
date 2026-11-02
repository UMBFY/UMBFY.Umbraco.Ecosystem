using UMBFY.Umbraco.Shared.Configuration;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Hub.Configuration;

/// <summary>
/// Discovers package configuration providers without hard-coding package ids.
/// Duplicate PackageId registrations fail fast.
/// </summary>
public sealed class HubConfigurationCatalog
{
    private readonly IReadOnlyDictionary<string, IUmbfyPackageConfigurationProvider> _providers;
    private readonly IUmbfyPackageRegistry _registry;

    public HubConfigurationCatalog(
        IEnumerable<IUmbfyPackageConfigurationProvider> providers,
        IUmbfyPackageRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(providers);
        ArgumentNullException.ThrowIfNull(registry);
        _registry = registry;

        var map = new Dictionary<string, IUmbfyPackageConfigurationProvider>(StringComparer.OrdinalIgnoreCase);
        foreach (IUmbfyPackageConfigurationProvider provider in providers)
        {
            ArgumentNullException.ThrowIfNull(provider);
            if (!provider.HasConfiguration)
            {
                continue;
            }

            if (!UmbfyPackageId.IsValid(provider.PackageId))
            {
                throw new InvalidOperationException(
                    $"Configuration provider '{provider.GetType().FullName}' declared an invalid PackageId.");
            }

            if (map.ContainsKey(provider.PackageId))
            {
                throw new InvalidOperationException(
                    $"Duplicate UMBFY configuration provider for package id '{provider.PackageId}'.");
            }

            map.Add(provider.PackageId, provider);
        }

        _providers = map;
    }

    public IReadOnlyList<UmbfyPackageInfo> GetConfigurablePackages() =>
        _registry.GetAll()
            .Where(package => package.HasCapability(UmbfyPackageCapabilities.Configuration) && _providers.ContainsKey(package.Id))
            .ToArray();

    public IUmbfyPackageConfigurationProvider? GetProvider(string packageId)
    {
        if (!UmbfyPackageId.IsValid(packageId))
        {
            return null;
        }

        return _providers.TryGetValue(packageId, out IUmbfyPackageConfigurationProvider? provider)
            ? provider
            : null;
    }
}
