using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using IHostingEnvironment = Umbraco.Cms.Core.Hosting.IHostingEnvironment;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Reads the Content Guard licence. Never throws; Ecosystem unavailability surfaces
/// as a non-usable <see cref="UmbfyLicenseState.Unavailable"/> result, which the
/// entitlement policy resolves to the Free matrix.
///
/// Ask <see cref="IContentGuardEntitlements"/> for a capability rather than reading
/// <see cref="UmbfyLicenseInfo.IsUsable"/> directly: "usable" says a licence was
/// read, not which features it includes.
///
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
        if (IsDevelopmentHost())
        {
            return Task.FromResult(DevelopmentHost());
        }

        // Hub is optional. Requiring IUmbfyLicenseContext in the constructor broke
        // standalone Content Guard installs (no Hub) at DI validation / boot.
        IUmbfyLicenseContext? licenses = _services.GetService<IUmbfyLicenseContext>();
        if (licenses is null)
        {
            return Task.FromResult(StandaloneFree());
        }

        return licenses.GetAsync(ContentGuardConstants.PackageId, cancellationToken);
    }

    /// <summary>
    /// The address in the browser, or of the website when nobody asked. Work without any known address is not
    /// "development": that would make background work on a live site free.
    /// </summary>
    private bool IsDevelopmentHost() =>
        UmbfyLicenseHosts.IsDevelopment(
            _services.GetService<IHttpContextAccessor>()?.HttpContext?.Request.Host.Host
            ?? _services.GetService<IHostingEnvironment>()?.ApplicationMainUrl?.Host);

    /// <summary>Development hosts have every feature with no licence (ADR-0009), with or without the Hub.</summary>
    private static UmbfyLicenseInfo DevelopmentHost() =>
        new()
        {
            PackageId = ContentGuardConstants.PackageId,
            State = UmbfyLicenseState.Active,
            IsUsable = true,
            PlanName = "Development",
            Edition = ContentGuardEntitlementPolicy.EditionEnterprise,
        };

    /// <summary>
    /// No Hub, so no licence context. Content Guard still runs, but on the Free
    /// matrix only: <see cref="UmbfyLicenseInfo.IsUsable"/> stays false so nothing
    /// treats the absence of a licence as a paid entitlement.
    ///
    /// This used to report Active/usable, which meant removing the Hub package
    /// granted every paid capability.
    /// </summary>
    internal static UmbfyLicenseInfo StandaloneFree() =>
        new()
        {
            PackageId = ContentGuardConstants.PackageId,
            State = UmbfyLicenseState.Unavailable,
            IsUsable = false,
            PlanName = "Standalone",
            Edition = ContentGuardEntitlementPolicy.EditionFree,
            Reason = "UMBFY Hub is not installed, so no licence can be read. "
                + "Free features are available; paid features need Hub and a licence.",
        };
}
