namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>
/// DI-backed package registry. Collects <see cref="IUmbfyPackage"/> registrations and rejects duplicate IDs.
/// </summary>
public sealed class UmbfyPackageRegistry : IUmbfyPackageRegistry
{
    private readonly IReadOnlyList<UmbfyPackageInfo> _packages;
    private readonly IReadOnlyDictionary<string, UmbfyPackageInfo> _byId;

    public UmbfyPackageRegistry(IEnumerable<IUmbfyPackage> packages)
    {
        ArgumentNullException.ThrowIfNull(packages);

        var byId = new Dictionary<string, UmbfyPackageInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (IUmbfyPackage package in packages)
        {
            ArgumentNullException.ThrowIfNull(package);
            UmbfyPackageInfo info = UmbfyPackageInfo.From(package);

            if (byId.ContainsKey(info.Id))
            {
                throw new InvalidOperationException(
                    $"Duplicate UMBFY package registration for id '{info.Id}'. " +
                    "Each package must register a unique stable Id.");
            }

            byId.Add(info.Id, info);
        }

        _packages = byId.Values
            .OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase)
            .ThenBy(package => package.Id, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        _byId = byId;
    }

    public int Count => _packages.Count;

    public IReadOnlyList<UmbfyPackageInfo> GetAll() => _packages;

    public UmbfyPackageInfo? GetById(string packageId)
    {
        if (!UmbfyPackageId.IsValid(packageId))
        {
            return null;
        }

        return _byId.TryGetValue(packageId, out UmbfyPackageInfo? info) ? info : null;
    }

    public bool Contains(string packageId) => GetById(packageId) is not null;
}
