namespace UMBFY.Umbraco.Shared.Support;

/// <summary>
/// Optional Hub support/feedback surface for a package.
/// Implement in a later Hub phase; packages declare <see cref="PackageRegistry.UmbfyPackageCapabilities.Support"/> when ready.
/// </summary>
public interface IUmbfyPackageSupportProvider
{
    /// <summary>Stable package id this provider belongs to.</summary>
    string PackageId { get; }

    /// <summary>True when the package exposes Hub-managed support actions.</summary>
    bool HasSupport { get; }
}
