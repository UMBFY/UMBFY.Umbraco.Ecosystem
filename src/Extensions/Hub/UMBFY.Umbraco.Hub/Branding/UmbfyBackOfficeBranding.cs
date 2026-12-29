using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Manifest;
using Umbraco.Cms.Infrastructure.Manifest;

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
    /// <see cref="ContentSettings"/>: Umbraco's backoffice graphics endpoint looks the value up in the web root's file
    /// provider as <c>/umbraco/</c> + value, so the files ship in <c>wwwroot/umbraco/umbfy-hub/branding/</c>.
    /// </summary>
    /// <remarks>
    /// Never use <c>../</c> here. A published app resolves it on disk, but under <c>dotnet run</c> the web root also
    /// serves package files from the static web assets manifest, which does not resolve <c>..</c>: every image was a
    /// 404 there (1.1.0).
    /// </remarks>
    public const string AssetsPath = "umbfy-hub/branding/";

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
    public const string LoginBackground = UmbfyHubBrandingOptions.AssetsPath + "login-background.webp";
    public const string LogoOnDark = UmbfyHubBrandingOptions.AssetsPath + "umbfy-logo-light.svg";
    public const string LogoOnLight = UmbfyHubBrandingOptions.AssetsPath + "umbfy-logo-dark.svg";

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

        // Both sit on dark: the logo on the backoffice header, the alternative on the illustration of the install,
        // upgrade and error screens. Those screens set no size, so the SVG carries its own (249 x 60).
        options.BackOfficeLogo = Pick(options.BackOfficeLogo, defaults.BackOfficeLogo, LogoOnDark);
        options.BackOfficeLogoAlternative = Pick(options.BackOfficeLogoAlternative, defaults.BackOfficeLogoAlternative, LogoOnDark);
    }

    public static string Pick(string? current, string umbracoDefault, string umbfy) =>
        string.IsNullOrWhiteSpace(current) || string.Equals(current, umbracoDefault, StringComparison.OrdinalIgnoreCase)
            ? umbfy
            : current;
}

/// <summary>
/// Adds a small public <c>appEntryPoint</c> to the login screen when branding is enabled. It hides Umbraco's decorative
/// curves over the banner via the <c>--umb-login-*</c> custom properties. Returned from C# rather than an
/// <c>umbraco-package.json</c> file so nothing is loaded on the login page while branding is off.
/// </summary>
public sealed class UmbfyLoginBrandingManifestReader : IPackageManifestReader
{
    public const string ScriptPath = "/App_Plugins/UMBFY.Hub/assets/branding/login-branding.js";

    private readonly IOptions<UmbfyHubBrandingOptions> _branding;

    public UmbfyLoginBrandingManifestReader(IOptions<UmbfyHubBrandingOptions> branding) => _branding = branding;

    /// <summary>
    /// Adds the reader as the <em>first</em> <see cref="IPackageManifestReader"/>. Umbraco's manifest service reads all
    /// of them, but <c>PackagingService</c> takes a single reader (the last registered) to list installed packages, so
    /// that one must stay Umbraco's own.
    /// </summary>
    public static void Register(IServiceCollection services)
    {
        if (services.Any(d => d.ServiceType == typeof(IPackageManifestReader)
                              && d.ImplementationType == typeof(UmbfyLoginBrandingManifestReader)))
        {
            return;
        }

        services.Insert(0, ServiceDescriptor.Singleton<IPackageManifestReader, UmbfyLoginBrandingManifestReader>());
    }

    public Task<IEnumerable<PackageManifest>> ReadPackageManifestsAsync()
    {
        if (!_branding.Value.Enabled)
        {
            return Task.FromResult(Enumerable.Empty<PackageManifest>());
        }

        PackageManifest manifest = new()
        {
            Id = "UMBFY.Hub.LoginBranding",
            Name = "UMBFY Hub (login screen branding)",
            AllowPublicAccess = true,
            AllowTelemetry = false,
            Extensions =
            [
                new
                {
                    type = "appEntryPoint",
                    alias = "UMBFY.Hub.LoginBranding.EntryPoint",
                    name = "UMBFY login branding",
                    js = ScriptPath,
                },
            ],
        };

        return Task.FromResult<IEnumerable<PackageManifest>>([manifest]);
    }
}
