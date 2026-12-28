using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Defaults a Starter Kit site gets for its UMBFY Hub, supplied as configuration rather than Hub types (packages never
/// reference the Hub, ADR-0002).
/// <para>
/// The Hub keeps its UMBFY backoffice branding (login banner, login logo, header logo) off, so installing any UMBFY
/// package never rebrands a backoffice on its own. A Starter Kit site is a UMBFY-built website, so the Starter Kit
/// turns that branding on: <c>UMBFY:Hub:Branding:Enabled = true</c>.
/// </para>
/// <para>
/// The value is added as the <em>first</em> configuration source, so it has the lowest priority: anything the site
/// sets itself (appsettings, environment variables, user secrets, Key Vault) wins. A site that wants Umbraco's own
/// login screen sets <c>UMBFY:Hub:Branding:Enabled</c> to <c>false</c>; a site that wants its client's logo sets
/// Umbraco's own <c>Umbraco:CMS:Content</c> images, which the Hub never replaces.
/// </para>
/// </summary>
public static class StarterKitHubDefaults
{
    public const string BrandingEnabledKey = "UMBFY:Hub:Branding:Enabled";

    /// <summary>
    /// Adds the defaults below every other configuration source. Returns <c>false</c> when the host's configuration
    /// cannot take another source (it is not a <see cref="IConfigurationBuilder"/>); the Hub's own defaults then apply.
    /// </summary>
    public static bool Apply(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        if (configuration is not IConfigurationBuilder builder)
        {
            return false;
        }

        if (builder.Sources.OfType<StarterKitDefaultsSource>().Any())
        {
            return true;
        }

        // ASP.NET Core's ConfigurationManager (what Umbraco's builder.Config is) rebuilds its providers when Sources
        // changes, so the value is readable at once.
        builder.Sources.Insert(0, new StarterKitDefaultsSource
        {
            InitialData = new Dictionary<string, string?> { [BrandingEnabledKey] = "true" },
        });

        return true;
    }

    /// <summary>Marker type so the defaults are added once, even if the composer runs twice.</summary>
    private sealed class StarterKitDefaultsSource : MemoryConfigurationSource;
}
