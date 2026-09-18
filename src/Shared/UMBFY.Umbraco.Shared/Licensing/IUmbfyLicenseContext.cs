namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Resolves package license usability for Hub-connected packages.
/// Implementations must not perform synchronous remote calls on the critical boot path.
/// </summary>
public interface IUmbfyLicenseContext
{
    /// <summary>
    /// Returns the typed license evaluation for <paramref name="packageId"/>.
    /// Never throws for remote/Ecosystem unavailability — returns
    /// <see cref="UmbfyLicenseState.Unavailable"/> (or offline-usable cache) instead.
    /// </summary>
    Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default);
}
