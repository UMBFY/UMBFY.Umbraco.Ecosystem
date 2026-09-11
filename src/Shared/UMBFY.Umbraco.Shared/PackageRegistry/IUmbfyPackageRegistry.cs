namespace UMBFY.Umbraco.Shared.PackageRegistry;

/// <summary>Read-only registry of discovered UMBFY packages.</summary>
public interface IUmbfyPackageRegistry
{
    /// <summary>All registered packages in deterministic name/id order.</summary>
    IReadOnlyList<UmbfyPackageInfo> GetAll();

    /// <summary>Looks up a package by stable id. Returns null when unknown or id is invalid.</summary>
    UmbfyPackageInfo? GetById(string packageId);

    /// <summary>True when a package with the given id is registered.</summary>
    bool Contains(string packageId);

    /// <summary>Number of registered packages.</summary>
    int Count { get; }
}
