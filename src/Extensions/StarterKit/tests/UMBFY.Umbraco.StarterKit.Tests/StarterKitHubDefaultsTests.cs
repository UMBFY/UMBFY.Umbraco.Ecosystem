using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Memory;
using UMBFY.Umbraco.StarterKit.Composers;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>A Starter Kit site gets the UMBFY backoffice branding unless its own configuration says otherwise.</summary>
public sealed class StarterKitHubDefaultsTests
{
    [Fact]
    public void Turns_hub_branding_on_when_the_site_sets_nothing()
    {
        var configuration = new ConfigurationManager();

        Assert.True(StarterKitHubDefaults.Apply(configuration));

        Assert.Equal("true", configuration[StarterKitHubDefaults.BrandingEnabledKey]);
        Assert.True(configuration.GetValue<bool>(StarterKitHubDefaults.BrandingEnabledKey));
    }

    [Theory]
    [InlineData("false")]
    [InlineData("False")]
    public void The_sites_own_setting_wins_even_when_it_was_added_first(string value)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { [StarterKitHubDefaults.BrandingEnabledKey] = value });

        StarterKitHubDefaults.Apply(configuration);

        Assert.False(configuration.GetValue<bool>(StarterKitHubDefaults.BrandingEnabledKey));
    }

    [Fact]
    public void The_sites_own_setting_wins_when_it_is_added_later()
    {
        var configuration = new ConfigurationManager();
        StarterKitHubDefaults.Apply(configuration);

        // For example environment variables or Key Vault added by the host after the composers ran.
        configuration.AddInMemoryCollection(new Dictionary<string, string?> { [StarterKitHubDefaults.BrandingEnabledKey] = "false" });

        Assert.False(configuration.GetValue<bool>(StarterKitHubDefaults.BrandingEnabledKey));
    }

    [Fact]
    public void Adds_the_defaults_once()
    {
        var configuration = new ConfigurationManager();

        StarterKitHubDefaults.Apply(configuration);
        StarterKitHubDefaults.Apply(configuration);

        Assert.Single(((IConfigurationBuilder)configuration).Sources.OfType<MemoryConfigurationSource>(),
            source => source.InitialData?.Any(pair => pair.Key == StarterKitHubDefaults.BrandingEnabledKey) == true);
    }

    [Fact]
    public void Leaves_a_read_only_configuration_alone()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();

        Assert.False(StarterKitHubDefaults.Apply(configuration));
        Assert.Null(configuration[StarterKitHubDefaults.BrandingEnabledKey]);
    }

    [Fact]
    public void Composer_applies_the_defaults_before_anything_else()
    {
        string source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit",
            "Composers", "StarterKitComposer.cs"));
        int compose = source.IndexOf("public void Compose(IUmbracoBuilder builder)", StringComparison.Ordinal);
        int apply = source.IndexOf("StarterKitHubDefaults.Apply(builder.Config);", StringComparison.Ordinal);
        int firstRegistration = source.IndexOf("builder.Services", compose, StringComparison.Ordinal);

        Assert.True(compose >= 0 && apply > compose && apply < firstRegistration,
            "StarterKitComposer.Compose must call StarterKitHubDefaults.Apply(builder.Config) first.");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
