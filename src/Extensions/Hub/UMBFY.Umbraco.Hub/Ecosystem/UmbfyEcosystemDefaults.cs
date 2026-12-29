using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// The platform addresses the Hub ships with, so "Connect account" works without appsettings. They only make
/// connecting possible: nothing is sent until an administrator connects (<see cref="UmbfyInstallationRegistrar"/>).
/// </summary>
public static class UmbfyEcosystemDefaults
{
    public const string BaseUrl = "https://api.umbfy.com/";

    public const string PublicPortalBaseUrl = "https://portal.umbfy.com/";

    /// <summary>
    /// Fills <paramref name="options"/> from the site's <c>UMBFY:Ecosystem</c> section, with the shipped values for
    /// what it leaves out. The live portal is only assumed next to the live API: a site pointed at another API, or with
    /// <c>Enabled: false</c>, gets portal links only when it names its portal.
    /// </summary>
    public static void Apply(UmbfyEcosystemOptions options, IConfiguration section)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(section);

        options.Enabled = true;
        section.Bind(options);

        if (string.IsNullOrWhiteSpace(options.BaseUrl))
        {
            options.BaseUrl = BaseUrl;
        }

        if (string.IsNullOrWhiteSpace(options.PublicPortalBaseUrl)
            && options.Enabled
            && string.Equals(options.BaseUrl.Trim().TrimEnd('/'), BaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
        {
            options.PublicPortalBaseUrl = PublicPortalBaseUrl;
        }
    }
}
