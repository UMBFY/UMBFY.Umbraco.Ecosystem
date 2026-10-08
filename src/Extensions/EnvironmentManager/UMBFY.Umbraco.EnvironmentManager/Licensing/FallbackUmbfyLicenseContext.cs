using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

/// <summary>
/// Used when Hub's <see cref="IUmbfyLicenseContext"/> is not registered (tests / isolated package).
/// Never fabricates Active paid licenses.
/// </summary>
public sealed class FallbackUmbfyLicenseContext : IUmbfyLicenseContext
{
    public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
        Task.FromResult(UmbfyLicenseInfo.Unavailable(
            packageId,
            reason: "No Hub license context is registered; use a signed offline license for paid features."));
}
