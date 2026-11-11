using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Branding;
using Umbraco.Cms.Core.Configuration.Models;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class HubBackOfficeBrandingTests
{
    [Fact]
    public void Disabled_By_Default_Leaves_Umbraco_Images()
    {
        ContentSettings settings = Resolve(new Dictionary<string, string?>());
        var defaults = new ContentSettings();

        Assert.Equal(defaults.LoginBackgroundImage, settings.LoginBackgroundImage);
        Assert.Equal(defaults.LoginLogoImage, settings.LoginLogoImage);
        Assert.Equal(defaults.BackOfficeLogo, settings.BackOfficeLogo);
    }

    [Fact]
    public void Enabled_Uses_Umbfy_Images()
    {
        ContentSettings settings = Resolve(new Dictionary<string, string?> { ["UMBFY:Hub:Branding:Enabled"] = "true" });

        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LoginBackground, settings.LoginBackgroundImage);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, settings.LoginLogoImage);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnLight, settings.LoginLogoImageAlternative);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, settings.BackOfficeLogo);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnLight, settings.BackOfficeLogoAlternative);
    }

    [Fact]
    public void Site_Values_Win_Over_Umbfy_Images()
    {
        ContentSettings settings = Resolve(new Dictionary<string, string?>
        {
            ["UMBFY:Hub:Branding:Enabled"] = "true",
            ["Umbraco:CMS:Content:LoginLogoImage"] = "/media/client/logo-white.svg",
            ["Umbraco:CMS:Content:BackOfficeLogo"] = "/media/client/logo-header.svg",
        });

        Assert.Equal("/media/client/logo-white.svg", settings.LoginLogoImage);
        Assert.Equal("/media/client/logo-header.svg", settings.BackOfficeLogo);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LoginBackground, settings.LoginBackgroundImage);
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnLight, settings.BackOfficeLogoAlternative);
    }

    [Fact]
    public void Shipped_Images_Exist_In_The_Client_Public_Folder()
    {
        string root = FindHubProjectDirectory();
        foreach (string url in new[]
                 {
                     UmbfyBackOfficeBrandingConfigurer.LoginBackground,
                     UmbfyBackOfficeBrandingConfigurer.LogoOnDark,
                     UmbfyBackOfficeBrandingConfigurer.LogoOnLight,
                 })
        {
            // Client/public is copied to wwwroot/App_Plugins/UMBFY.Hub by the client build.
            string relative = url["../App_Plugins/UMBFY.Hub/".Length..];
            string path = Path.Combine(root, "Client", "public", relative.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"Missing {path}");
        }
    }

    private static ContentSettings Resolve(Dictionary<string, string?> values)
    {
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        ServiceCollection services = new();
        services.AddOptions<ContentSettings>().Bind(config.GetSection("Umbraco:CMS:Content"));
        services.AddOptions<UmbfyHubBrandingOptions>().Bind(config.GetSection(UmbfyHubBrandingOptions.SectionName));
        services.AddSingleton<IPostConfigureOptions<ContentSettings>, UmbfyBackOfficeBrandingConfigurer>();
        return services.BuildServiceProvider().GetRequiredService<IOptions<ContentSettings>>().Value;
    }

    private static string FindHubProjectDirectory()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, "src", "Extensions", "Hub", "UMBFY.Umbraco.Hub");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Hub project directory not found.");
    }
}
