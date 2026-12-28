using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Domain.Hosting;
using UMBFY.Umbraco.SiteTransfer.Domain.Onboarding;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Onboarding;

/// <summary>Precedence contract: configuration &gt; backoffice (database) &gt; package default.</summary>
public sealed class LocalSettingsOptionsConfigurerTests
{
    [Fact]
    public void Applies_Stored_Values_When_Configuration_Is_Silent()
    {
        var options = new SiteTransferOptions();

        Apply(
            options,
            new LocalSettings
            {
                LocalIdentity = "ACME-STAGING",
                LocalEnvironmentType = "staging",
                NodeInstanceIdentity = "node-1",
                AllowHttpForLocalhost = false,
                AllowPrivateNetworkEndpoints = true,
                ConnectionTimeoutSeconds = 30,
                SnapshotRetentionCount = 5,
                RequireConfirmedClusterTopologyForMutation = false,
            });

        Assert.Equal("ACME-STAGING", options.LocalIdentity);
        Assert.Equal("Staging", options.LocalEnvironmentType);
        Assert.Equal("node-1", options.NodeInstanceIdentity);
        Assert.False(options.AllowHttpForLocalhost);
        Assert.True(options.AllowPrivateNetworkEndpoints);
        Assert.Equal(30, options.ConnectionTimeoutSeconds);
        Assert.Equal(5, options.SnapshotRetentionCount);
        Assert.False(options.RequireConfirmedClusterTopologyForMutation);
    }

    [Fact]
    public void Configuration_Wins_Over_Stored_Values()
    {
        var options = new SiteTransferOptions
        {
            LocalIdentity = "FROM-APPSETTINGS",
            ConnectionTimeoutSeconds = 7,
        };

        Apply(
            options,
            new LocalSettings { LocalIdentity = "FROM-DATABASE", ConnectionTimeoutSeconds = 45 },
            new Dictionary<string, string?>
            {
                ["UMBFY:SiteTransfer:LocalIdentity"] = "FROM-APPSETTINGS",
                ["UMBFY:SiteTransfer:ConnectionTimeoutSeconds"] = "7",
            });

        Assert.Equal("FROM-APPSETTINGS", options.LocalIdentity);
        Assert.Equal(7, options.ConnectionTimeoutSeconds);
    }

    [Fact]
    public void Ignores_Unparseable_Or_Out_Of_Range_Stored_Values()
    {
        var options = new SiteTransferOptions();
        int defaultRetention = options.SnapshotRetentionCount;

        Apply(
            options,
            new LocalSettings
            {
                LocalEnvironmentType = "NotAnEnvironmentType",
                ConnectionTimeoutSeconds = 0,
                SnapshotRetentionCount = 5000,
            });

        Assert.Equal("Local", options.LocalEnvironmentType);
        Assert.Equal(15, options.ConnectionTimeoutSeconds);
        Assert.Equal(defaultRetention, options.SnapshotRetentionCount);
    }

    [Fact]
    public void Never_Touches_Settings_That_Are_Not_Backoffice_Owned()
    {
        var options = new SiteTransferOptions
        {
            RemoteApiKey = "configured-key",
            AllowUnauthenticatedRemoteReads = false,
            TrustTestLicenseKey = false,
            HostingProvider = HostingProvider.Azure,
        };

        Apply(options, new LocalSettings { LocalIdentity = "ACME" });

        Assert.Equal("configured-key", options.RemoteApiKey);
        Assert.False(options.AllowUnauthenticatedRemoteReads);
        Assert.False(options.TrustTestLicenseKey);
        Assert.Equal(HostingProvider.Azure, options.HostingProvider);
    }

    private static void Apply(
        SiteTransferOptions options,
        LocalSettings stored,
        IDictionary<string, string?>? configuration = null)
    {
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(configuration ?? new Dictionary<string, string?>())
            .Build();

        LocalSettingsOptionsConfigurer.Apply(options, stored, new SiteTransferConfiguredKeys(config));
    }
}
