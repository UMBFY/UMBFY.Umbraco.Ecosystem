using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Onboarding;

public sealed class LocalSettingsServiceTests
{
    [Fact]
    public async Task Saves_Identity_And_Type()
    {
        (LocalSettingsService service, InMemoryLocalSettingsStore store, _) = Build();

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings { LocalIdentity = "ACME-PROD", LocalEnvironmentType = "production" },
            "tester");

        Assert.True(result.Succeeded);
        Assert.Equal("ACME-PROD", store.Current.LocalIdentity);
        Assert.Equal("tester", store.Current.UpdatedBy);
    }

    [Theory]
    [InlineData("a")]
    [InlineData("has spaces")]
    [InlineData("bad/slash")]
    public async Task Rejects_Invalid_Identity(string identity)
    {
        (LocalSettingsService service, _, _) = Build();

        LocalSettingsSaveResult result = await service.SaveAsync(new LocalSettings { LocalIdentity = identity }, "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidLocalIdentity", result.ErrorCode);
    }

    [Fact]
    public async Task Rejects_Unknown_Environment_Type()
    {
        (LocalSettingsService service, _, _) = Build();

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings { LocalEnvironmentType = "Banana" },
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidEnvironmentType", result.ErrorCode);
    }

    [Fact]
    public async Task Rejects_Out_Of_Range_Timeout()
    {
        (LocalSettingsService service, _, _) = Build();

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings { ConnectionTimeoutSeconds = 600 },
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidConnectionTimeout", result.ErrorCode);
    }

    [Fact]
    public async Task Refuses_To_Overwrite_A_Key_Pinned_In_Configuration()
    {
        (LocalSettingsService service, _, _) = Build(
            configuration: new Dictionary<string, string?>
            {
                ["UMBFY:EnvironmentManager:LocalIdentity"] = "FROM-APPSETTINGS",
            },
            options: new EnvironmentManagerOptions { LocalIdentity = "FROM-APPSETTINGS" });

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings { LocalIdentity = "FROM-BACKOFFICE" },
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("SettingPinnedByConfiguration", result.ErrorCode);
        Assert.Contains("UMBFY:EnvironmentManager:LocalIdentity", result.Error);
    }

    [Fact]
    public async Task Allows_Resaving_The_Same_Value_As_Configuration()
    {
        (LocalSettingsService service, _, _) = Build(
            configuration: new Dictionary<string, string?>
            {
                ["UMBFY:EnvironmentManager:LocalIdentity"] = "PINNED",
            },
            options: new EnvironmentManagerOptions { LocalIdentity = "PINNED" });

        LocalSettingsSaveResult result = await service.SaveAsync(new LocalSettings { LocalIdentity = "pinned" }, "tester");

        Assert.True(result.Succeeded);
    }

    [Fact]
    public void Reports_Provenance_Per_Key()
    {
        (LocalSettingsService service, InMemoryLocalSettingsStore store, _) = Build(
            configuration: new Dictionary<string, string?>
            {
                ["UMBFY:EnvironmentManager:ConnectionTimeoutSeconds"] = "20",
            },
            options: new EnvironmentManagerOptions { LocalIdentity = "DB-IDENTITY", ConnectionTimeoutSeconds = 20 });
        store.Current = new LocalSettings { LocalIdentity = "DB-IDENTITY" };

        IReadOnlyList<EffectiveSetting> described = service.DescribeEffectiveSettings();

        EffectiveSetting identity = described.Single(s => s.Key == nameof(EnvironmentManagerOptions.LocalIdentity));
        EffectiveSetting timeout = described.Single(s => s.Key == nameof(EnvironmentManagerOptions.ConnectionTimeoutSeconds));
        EffectiveSetting retention = described.Single(s => s.Key == nameof(EnvironmentManagerOptions.SnapshotRetentionCount));

        Assert.Equal(SettingSource.Database, identity.Source);
        Assert.True(identity.IsEditable);
        Assert.Equal(SettingSource.Configuration, timeout.Source);
        Assert.False(timeout.IsEditable);
        Assert.Equal(SettingSource.Default, retention.Source);
    }

    [Fact]
    public void Suggests_An_Identity_From_The_Host()
    {
        (LocalSettingsService service, _, _) = Build();

        string suggestion = service.SuggestLocalIdentity();

        Assert.Equal("ACME-WEB-PRODUCTION", suggestion);
    }

    [Fact]
    public async Task Save_Invalidates_The_Options_Overlay()
    {
        (LocalSettingsService service, _, LocalSettingsOverlay overlay) = Build();
        bool notified = false;
        overlay.GetReloadToken().RegisterChangeCallback(_ => notified = true, null);

        await service.SaveAsync(new LocalSettings { LocalIdentity = "NEW-IDENTITY" }, "tester");

        Assert.True(notified);
        Assert.Equal("NEW-IDENTITY", overlay.Current.LocalIdentity);
    }

    [Fact]
    public async Task Save_KeepsWhatWasNotSubmitted()
    {
        // The settings screen sends only what changed. Storing that as given dropped every other saved setting.
        (LocalSettingsService service, InMemoryLocalSettingsStore store, _) = Build();
        store.Current = new LocalSettings
        {
            DisplayName = "Acme staging",
            LocalIdentity = "ACME-STAGING",
            AllowInboundDeployments = true,
            DeploymentRules = new Dictionary<string, string> { ["Staging"] = "Direct" },
        };

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings
            {
                DisplayName = "",
                ConnectionTimeoutSeconds = 30,
                DeploymentRules = new Dictionary<string, string> { ["production"] = "confirm" },
            },
            "tester");

        Assert.True(result.Succeeded, result.Error);
        Assert.Null(store.Current.DisplayName);
        Assert.Equal("ACME-STAGING", store.Current.LocalIdentity);
        Assert.Equal(30, store.Current.ConnectionTimeoutSeconds);
        Assert.True(store.Current.AllowInboundDeployments);
        Assert.Equal("Direct", store.Current.DeploymentRules!["Staging"]);
        Assert.Equal("Confirm", store.Current.DeploymentRules["Production"]);
    }

    [Theory]
    [InlineData("Production", "Sometimes")]
    [InlineData("Production", "2")]
    [InlineData("Moon", "Direct")]
    public async Task Rejects_AnUnknownDeploymentRule(string type, string rule)
    {
        (LocalSettingsService service, _, _) = Build();

        LocalSettingsSaveResult result = await service.SaveAsync(
            new LocalSettings { DeploymentRules = new Dictionary<string, string> { [type] = rule } },
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidDeploymentRule", result.ErrorCode);
    }

    [Fact]
    public async Task DeploymentRule_PinnedInConfiguration_CannotBeLoosenedHere()
    {
        var configuration = new Dictionary<string, string?>
        {
            ["UMBFY:EnvironmentManager:DeploymentRules:Production"] = "Approval",
        };
        (LocalSettingsService service, _, _) = Build(configuration);
        var direct = new LocalSettings { DeploymentRules = new Dictionary<string, string> { ["Production"] = "Direct" } };

        LocalSettingsSaveResult result = await service.SaveAsync(direct, "tester");
        Assert.Equal("SettingPinnedByConfiguration", result.ErrorCode);

        // Nor does a value that was stored before configuration pinned it.
        var options = new EnvironmentManagerOptions();
        LocalSettingsOptionsConfigurer.Apply(
            options,
            direct,
            new EnvironmentManagerConfiguredKeys(new ConfigurationBuilder().AddInMemoryCollection(configuration).Build()));
        Assert.Equal(DeploymentRule.Approval, options.DeploymentRules.Production);
    }

    private static (LocalSettingsService Service, InMemoryLocalSettingsStore Store, LocalSettingsOverlay Overlay) Build(
        IDictionary<string, string?>? configuration = null,
        EnvironmentManagerOptions? options = null)
    {
        var store = new InMemoryLocalSettingsStore();
        IConfiguration config = new ConfigurationBuilder()
            .AddInMemoryCollection(configuration ?? new Dictionary<string, string?>())
            .Build();
        var configuredKeys = new EnvironmentManagerConfiguredKeys(config);
        var overlay = new LocalSettingsOverlay(
            new SingleServiceProvider(store),
            NullLogger<LocalSettingsOverlay>.Instance);

        var service = new LocalSettingsService(
            store,
            overlay,
            configuredKeys,
            EnvironmentManagerOptionsFor(options ?? new EnvironmentManagerOptions()),
            new FakeHostEnvironment());

        return (service, store, overlay);
    }

    private sealed class InMemoryLocalSettingsStore : ILocalSettingsStore
    {
        public LocalSettings Current { get; set; } = LocalSettings.Empty;

        public Task<LocalSettings> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(Current);

        public Task<LocalSettings> SaveAsync(LocalSettings settings, CancellationToken cancellationToken = default)
        {
            Current = settings;
            return Task.FromResult(settings);
        }
    }

    private sealed class SingleServiceProvider : IServiceProvider
    {
        private readonly ILocalSettingsStore _store;

        public SingleServiceProvider(ILocalSettingsStore store) => _store = store;

        public object? GetService(Type serviceType) =>
            serviceType == typeof(ILocalSettingsStore) ? _store : null;
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Acme.Web";
        public string EnvironmentName { get; set; } = "Production";
        public string ContentRootPath { get; set; } = "/";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } =
            new Microsoft.Extensions.FileProviders.NullFileProvider();
    }
}
