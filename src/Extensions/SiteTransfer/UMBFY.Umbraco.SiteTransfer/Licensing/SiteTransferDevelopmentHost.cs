using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using IHostingEnvironment = Umbraco.Cms.Core.Hosting.IHostingEnvironment;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>Development hosts (localhost, loopback, *.localhost, *.local, *.test) have every feature with no licence (ADR-0009). Changing a live target still needs one, see <see cref="SiteTransferTargetEntitlements"/>.</summary>
public sealed class SiteTransferDevelopmentHost
{
    /// <summary>What the licence status shows instead of an edition.</summary>
    public const string Edition = "Development";

    private readonly IHttpContextAccessor _http;
    private readonly IHostingEnvironment _hosting;

    public SiteTransferDevelopmentHost(IHttpContextAccessor http, IHostingEnvironment hosting)
    {
        _http = http;
        _hosting = hosting;
    }

    /// <summary>
    /// The address in the browser decides, or the address of the website when nobody asked. Work without any known address is
    /// not "development": that would make background work on a live site free.
    /// </summary>
    public bool IsCurrent => UmbfyLicenseHosts.IsDevelopment(Host);

    /// <summary>The address of this site, or null when it is not known.</summary>
    public string? Host => _http.HttpContext?.Request.Host.Host ?? _hosting.ApplicationMainUrl?.Host;
}
