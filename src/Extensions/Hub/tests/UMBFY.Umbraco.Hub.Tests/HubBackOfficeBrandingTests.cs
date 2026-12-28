using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Branding;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Manifest;
using Umbraco.Cms.Infrastructure.Manifest;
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
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, settings.BackOfficeLogoAlternative);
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
        Assert.Equal(UmbfyBackOfficeBrandingConfigurer.LogoOnDark, settings.BackOfficeLogoAlternative);
    }

    [Fact]
    public async Task Login_Script_Is_Registered_Publicly_Only_When_Enabled()
    {
        var off = new UmbfyLoginBrandingManifestReader(Options.Create(new UmbfyHubBrandingOptions()));
        Assert.Empty(await off.ReadPackageManifestsAsync());

        var on = new UmbfyLoginBrandingManifestReader(Options.Create(new UmbfyHubBrandingOptions { Enabled = true }));
        PackageManifest manifest = Assert.Single(await on.ReadPackageManifestsAsync());
        Assert.True(manifest.AllowPublicAccess);
        Assert.Single(manifest.Extensions);
    }

    [Fact]
    public void Umbraco_Reader_Stays_The_Single_Resolved_Reader()
    {
        ServiceCollection services = new();
        services.AddSingleton(Options.Create(new UmbfyHubBrandingOptions()));
        services.AddSingleton<IPackageManifestReader, StubReader>(); // stands in for Umbraco's own registration
        UmbfyLoginBrandingManifestReader.Register(services);
        UmbfyLoginBrandingManifestReader.Register(services);

        ServiceProvider provider = services.BuildServiceProvider();
        Assert.IsType<StubReader>(provider.GetRequiredService<IPackageManifestReader>());
        Assert.Equal(2, provider.GetServices<IPackageManifestReader>().Count());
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
                     UmbfyHubBrandingOptions.AssetsPath + "login-branding.js",
                 })
        {
            // Client/public is copied to wwwroot/App_Plugins/UMBFY.Hub by the client build.
            string relative = url["../App_Plugins/UMBFY.Hub/".Length..];
            string path = Path.Combine(root, "Client", "public", relative.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(path), $"Missing {path}");
        }
    }

    [Theory]
    [InlineData(UmbfyBackOfficeBrandingConfigurer.LogoOnDark)]
    [InlineData(UmbfyBackOfficeBrandingConfigurer.LogoOnLight)]
    public void Logos_Carry_Their_Own_Size_And_No_Script(string url)
    {
        // The install, upgrade and error screens show the image at its own size: without one it fills the screen.
        string svg = File.ReadAllText(Path.Combine(FindHubProjectDirectory(), "Client", "public", url["../App_Plugins/UMBFY.Hub/".Length..]));
        Assert.StartsWith("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"249\" height=\"60\"", svg, StringComparison.Ordinal);
        Assert.Contains("Technology for Growth", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", svg, StringComparison.OrdinalIgnoreCase);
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

    private sealed class StubReader : IPackageManifestReader
    {
        public Task<IEnumerable<PackageManifest>> ReadPackageManifestsAsync() =>
            Task.FromResult(Enumerable.Empty<PackageManifest>());
    }
}
