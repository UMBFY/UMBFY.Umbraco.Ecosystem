using UMBFY.Umbraco.ContentStudio.HubDiagnostics;
using UMBFY.Umbraco.ContentStudio.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentStudioHubRegistrationTests
{
    [Fact]
    public void Package_RegistersIntoTheSharedRegistryUnderItsStableId()
    {
        var registry = new UmbfyPackageRegistry([new ContentStudioUmbfyPackage()]);

        UmbfyPackageInfo? info = registry.GetById(ContentStudioConstants.PackageId);

        Assert.NotNull(info);
        Assert.Equal("Content Studio", info.Name);
        Assert.Equal(UmbfyPackageStatus.Active, info.Status);
        Assert.False(string.IsNullOrWhiteSpace(info.Description));
        Assert.Equal(new ContentStudioModule().Version, info.Version);
    }

    [Fact]
    public void Package_DeclaresNoLicensingCapability()
    {
        Assert.False(new ContentStudioUmbfyPackage().Capabilities.HasFlag(UmbfyPackageCapabilities.Licensing));
    }

    [Fact]
    public void Package_DocumentationUrlIsHttps()
    {
        Assert.StartsWith("https://", new ContentStudioUmbfyPackage().DocumentationUrl, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diagnostics_ArePublicAndDescribeTheFoundationRelease()
    {
        var provider = new ContentStudioDiagnosticsProvider(new ContentStudioModule());

        UmbfyDiagnosticsSnapshot snapshot = await provider.GetSnapshotAsync();

        Assert.Equal(ContentStudioConstants.PackageId, provider.PackageId);
        Assert.True(provider.HasDiagnostics);
        Assert.Equal(ContentStudioConstants.PackageId, snapshot.PackageId);
        Assert.Equal(["package.version", "features", "contentWrites"], snapshot.Entries.Select(e => e.Key).ToArray());
        Assert.All(snapshot.Entries, e => Assert.Equal(UmbfyDiagnosticsSensitivity.Public, e.Sensitivity));
        Assert.Equal("None", snapshot.Entries.Single(e => e.Key == "contentWrites").Value);
    }

    [Fact]
    public async Task Diagnostics_HonourCancellation()
    {
        var provider = new ContentStudioDiagnosticsProvider(new ContentStudioModule());
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetSnapshotAsync(cancelled.Token));
    }
}
