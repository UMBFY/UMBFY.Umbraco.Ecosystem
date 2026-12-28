using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Branding;
using UMBFY.Umbraco.StarterKit.Composers;
using Umbraco.Cms.Core.Configuration.Models;
using Xunit;

namespace UMBFY.Umbraco.Web.Tests;

/// <summary>
/// A site with the Starter Kit (and so the Hub) shows the UMBFY login screen and header logo, with no setting of its
/// own, exactly as a customer install from NuGet. The validation host sets no branding switch either.
/// </summary>
public sealed class StarterKitBackOfficeBrandingTests
{
    [Fact]
    public async Task Starter_kit_site_gets_the_umbfy_login_screen_and_header_logo()
    {
        using ServiceProvider services = Build(new Dictionary<string, string?>());

        ContentSettings content = services.GetRequiredService<IOptions<ContentSettings>>().Value;
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LoginBackground, content.LoginBackgroundImage);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, content.LoginLogoImage);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnLight, content.LoginLogoImageAlternative);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, content.BackOfficeLogo);

        // The login screen's script (hides Umbraco's curves over the banner) is offered too.
        var manifests = await new UmbfyLoginBrandingManifestReader(services.GetRequiredService<IOptions<UmbfyHubBrandingOptions>>())
            .ReadPackageManifestsAsync();
        Assert.Single(manifests);
    }

    [Fact]
    public void Site_can_keep_umbracos_own_login_screen()
    {
        using ServiceProvider services = Build(new Dictionary<string, string?> { ["UMBFY:Hub:Branding:Enabled"] = "false" });

        ContentSettings content = services.GetRequiredService<IOptions<ContentSettings>>().Value;
        var defaults = new ContentSettings();
        Assert.Equal(defaults.LoginBackgroundImage, content.LoginBackgroundImage);
        Assert.Equal(defaults.BackOfficeLogo, content.BackOfficeLogo);
    }

    [Fact]
    public void Site_logo_wins_over_the_umbfy_one()
    {
        using ServiceProvider services = Build(new Dictionary<string, string?>
        {
            ["Umbraco:CMS:Content:BackOfficeLogo"] = "/media/client/logo.svg",
        });

        ContentSettings content = services.GetRequiredService<IOptions<ContentSettings>>().Value;
        Assert.Equal("/media/client/logo.svg", content.BackOfficeLogo);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LoginBackground, content.LoginBackgroundImage);
    }

    // The same wiring as the composers: the site's configuration first, then the Starter Kit default, then the Hub's
    // option binding and its post-configure of Umbraco's ContentSettings.
    private static ServiceProvider Build(Dictionary<string, string?> site)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(site);
        Assert.True(StarterKitHubDefaults.Apply(configuration));

        var services = new ServiceCollection();
        services.AddOptions<ContentSettings>().Bind(configuration.GetSection("Umbraco:CMS:Content"));
        services.AddOptions<UmbfyHubBrandingOptions>().Bind(configuration.GetSection(UmbfyHubBrandingOptions.SectionName));
        services.AddSingleton<IPostConfigureOptions<ContentSettings>, UmbfyBackOfficeBrandingConfigurer>();
        return services.BuildServiceProvider();
    }
}
