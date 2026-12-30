using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyInstallationRegistrarTests
{
    private static IOptions<UmbfyEcosystemOptions> Site(bool enabled = true) =>
        Options.Create(new UmbfyEcosystemOptions { Enabled = enabled, BaseUrl = "https://api.umbfy.test/" });

    [Fact]
    public async Task FirstConnect_RegistersOnce_AlsoWhenPressedTwice()
    {
        StubEcosystemClient client = new();
        IOptions<UmbfyEcosystemOptions> options = Site();
        UmbfyInstallationRegistrar registrar = CreateRegistrar(client, options);

        bool[] results = await Task.WhenAll(registrar.EnsureRegisteredAsync(), registrar.EnsureRegisteredAsync());

        Assert.All(results, Assert.True);
        Assert.Equal(1, client.Registrations);
        Assert.True(HttpUmbfyEcosystemClient.IsConnected(options.Value));
    }

    [Fact]
    public async Task SavedCredentials_AreReused_InsteadOfRegisteringAgain()
    {
        string file = NewFile();
        await CreateRegistrar(new StubEcosystemClient(), Site(), file).EnsureRegisteredAsync();

        StubEcosystemClient afterRestart = new();
        IOptions<UmbfyEcosystemOptions> options = Site();
        Assert.True(await CreateRegistrar(afterRestart, options, file).EnsureRegisteredAsync());
        Assert.Equal(0, afterRestart.Registrations);
        Assert.Equal("credential", options.Value.Credential);
    }

    [Fact]
    public async Task Failure_CanBeRetried_AndSavesNothing()
    {
        string file = NewFile();
        StubEcosystemClient client = new() { RegistrationSucceeds = false };
        UmbfyInstallationRegistrar registrar = CreateRegistrar(client, Site(), file);

        Assert.False(await registrar.EnsureRegisteredAsync());
        Assert.False(await registrar.EnsureRegisteredAsync());
        Assert.Equal(2, client.Registrations);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public async Task TurnedOff_NeverRegisters()
    {
        StubEcosystemClient client = new();
        Assert.False(await CreateRegistrar(client, Site(enabled: false)).EnsureRegisteredAsync());
        Assert.Equal(0, client.Registrations);
    }

    internal static UmbfyInstallationRegistrar CreateRegistrar(
        IUmbfyEcosystemClient client,
        IOptions<UmbfyEcosystemOptions> options,
        string? file = null) =>
        new(
            client,
            new UmbfyEcosystemInstallStore(file ?? NewFile(), options),
            new UmbfyPackageRegistry([new HubUmbfyPackage()]),
            options,
            new Host(),
            NullLogger<UmbfyInstallationRegistrar>.Instance);

    private static string NewFile() =>
        Path.Combine(Path.GetTempPath(), "umbfy-hub-install-" + Guid.NewGuid().ToString("N"), "ecosystem-install.json");

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
