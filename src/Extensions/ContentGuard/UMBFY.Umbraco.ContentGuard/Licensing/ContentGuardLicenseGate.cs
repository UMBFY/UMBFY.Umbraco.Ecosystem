using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Content Guard premium license gate. Never throws; Ecosystem unavailability
/// surfaces as a non-usable <see cref="UmbfyLicenseState.Unavailable"/> result.
/// Must not be invoked on the critical Umbraco boot path.
/// </summary>
public interface IContentGuardLicenseGate
{
    Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default);
}

public sealed class ContentGuardLicenseGate : IContentGuardLicenseGate
{
    private readonly IServiceProvider _services;

    public ContentGuardLicenseGate(IServiceProvider services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
    }

    public Task<UmbfyLicenseInfo> EvaluateAsync(CancellationToken cancellationToken = default)
    {
        // Hub is optional. Requiring IUmbfyLicenseContext in the constructor broke
        // standalone Content Guard installs (no Hub) at DI validation / boot.
        IUmbfyLicenseContext? licenses = _services.GetService<IUmbfyLicenseContext>();
        if (licenses is null)
        {
            return Task.FromResult(StandaloneUsable());
        }

        return licenses.GetAsync(ContentGuardConstants.PackageId, cancellationToken);
    }

    internal static UmbfyLicenseInfo StandaloneUsable() =>
        new()
        {
            PackageId = ContentGuardConstants.PackageId,
            State = UmbfyLicenseState.Active,
            IsUsable = true,
            PlanName = "Standalone",
            Edition = "Free",
            Reason = "Hub is not installed; Content Guard runs in standalone mode.",
        };
}
