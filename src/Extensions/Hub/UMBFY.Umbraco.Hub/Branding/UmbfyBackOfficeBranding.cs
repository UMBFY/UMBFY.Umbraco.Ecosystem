using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Configuration.Models;

namespace UMBFY.Umbraco.Hub.Branding;

/// <summary>
/// <c>UMBFY:Hub:Branding</c>: puts the UMBFY logo and login banner on the Umbraco backoffice. Off by default, so
/// installing a UMBFY package never rebrands a site's backoffice on its own.
/// </summary>
public sealed class UmbfyHubBrandingOptions
{
    public const string SectionName = "UMBFY:Hub:Branding";

    /// <summary>
    /// Folder that holds the UMBFY backoffice images shipped with the Hub, as Umbraco expects it in
    /// <see cref="ContentSettings"/>: Umbraco resolves those image paths relative to <c>/umbraco/</c> in the web root,
    /// so <c>../App_Plugins/…</c> points at <c>/App_Plugins/UMBFY.Hub/assets/branding/</c>.
    /// </summary>
    public const string AssetsPath = "../App_Plugins/UMBFY.Hub/assets/branding/";

    /// <summary>Use the UMBFY login banner, login logo and backoffice header logo.</summary>
    public bool Enabled { get; set; }
}

/// <summary>
/// Applies the UMBFY images to Umbraco's own <see cref="ContentSettings"/> when branding is enabled. A value the site
/// set itself in <c>Umbraco:CMS:Content</c> always wins: only values still at Umbraco's default are replaced, so an
/// agency can keep a client's logo while the rest stays UMBFY.
/// </summary>
public sealed class UmbfyBackOfficeBrandingConfigurer : IPostConfigureOptions<ContentSettings>
{
    public const string LoginBackground = UmbfyHubBrandingOptions.AssetsPath + "login-background.svg";
    public const string LogoOnDark = UmbfyHubBrandingOptions.AssetsPath + "umbfy-logo-light.png";
    public const string LogoOnLight = UmbfyHubBrandingOptions.AssetsPath + "umbfy-logo-dark.png";

    private readonly IOptions<UmbfyHubBrandingOptions> _branding;

    public UmbfyBackOfficeBrandingConfigurer(IOptions<UmbfyHubBrandingOptions> branding) => _branding = branding;

    public void PostConfigure(string? name, ContentSettings options)
    {
        if (!_branding.Value.Enabled)
        {
            return;
        }

        var defaults = new ContentSettings();
        options.LoginBackgroundImage = Pick(options.LoginBackgroundImage, defaults.LoginBackgroundImage, LoginBackground);

        // The login logo sits on the banner (dark); the alternative is used on a light background (small screens).
        options.LoginLogoImage = Pick(options.LoginLogoImage, defaults.LoginLogoImage, LogoOnDark);
        options.LoginLogoImageAlternative = Pick(options.LoginLogoImageAlternative, defaults.LoginLogoImageAlternative, LogoOnLight);

        // The header logo sits on the dark backoffice header; the alternative is shown on light surfaces.
        options.BackOfficeLogo = Pick(options.BackOfficeLogo, defaults.BackOfficeLogo, LogoOnDark);
        options.BackOfficeLogoAlternative = Pick(options.BackOfficeLogoAlternative, defaults.BackOfficeLogoAlternative, LogoOnLight);
    }

    public static string Pick(string? current, string umbracoDefault, string umbfy) =>
        string.IsNullOrWhiteSpace(current) || string.Equals(current, umbracoDefault, StringComparison.OrdinalIgnoreCase)
            ? umbfy
            : current;
}
