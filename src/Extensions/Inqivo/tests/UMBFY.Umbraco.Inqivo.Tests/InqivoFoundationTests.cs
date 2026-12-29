using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Composers;
using UMBFY.Umbraco.Inqivo.HubDiagnostics;
using UMBFY.Umbraco.Inqivo.HubRegistration;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Composing;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class InqivoFoundationTests
{
    [Fact]
    public void Module_PreservesScaffoldIdentity()
    {
        var module = new InqivoModule();

        Assert.Equal("UMBFY.Umbraco.Inqivo", module.PackageId);
        Assert.Equal("umbfyInqivo", module.AliasPrefix);
        Assert.Equal("/App_Plugins/UMBFY.Inqivo", module.StaticAssetsPath);
        Assert.Equal("umbfyInqivo", InqivoConstants.SectionAlias);
    }

    [Fact]
    public void Composer_ImplementsUmbracoContract()
    {
        Assert.True(typeof(IComposer).IsAssignableFrom(typeof(InqivoComposer)));
    }

    [Fact]
    public void Registration_IsIdempotent_AndDiscoverableBySharedRegistry()
    {
        var services = new ServiceCollection();
        services.AddInqivoFoundation();
        services.AddInqivoFoundation();

        using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true,
        });

        IInqivoModule module = Assert.Single(provider.GetServices<IInqivoModule>());
        Assert.Same(module, provider.GetRequiredService<IInqivoModule>());
        Assert.IsType<InqivoModule>(module);

        IUmbfyPackage package = Assert.Single(provider.GetServices<IUmbfyPackage>());
        Assert.IsType<InqivoUmbfyPackage>(package);
        var registry = new UmbfyPackageRegistry(provider.GetServices<IUmbfyPackage>());
        Assert.True(registry.Contains(InqivoConstants.PackageId));
        Assert.Equal(InqivoConstants.PackageName, package.Name);
        Assert.Equal(UmbfyPackageStatus.Warning, package.Status);
        Assert.Equal(UmbfyPackageCapabilities.None, package.Capabilities);
        Assert.Equal(UmbfyPackageVersion.FromType(typeof(InqivoModule)), package.Version);
        Assert.IsType<InqivoDiagnosticsProvider>(Assert.Single(provider.GetServices<IUmbfyPackageDiagnosticsProvider>()));
    }

    [Fact]
    public void Registration_PreservesHostModuleOverride()
    {
        var services = new ServiceCollection();
        var module = new InqivoModule();
        services.AddSingleton<IInqivoModule>(module);
        services.AddInqivoFoundation();

        using ServiceProvider provider = services.BuildServiceProvider();
        Assert.Same(module, Assert.Single(provider.GetServices<IInqivoModule>()));
    }

    [Fact]
    public async Task Diagnostics_ReportsOnlyPublicFoundationMetadata()
    {
        var provider = new InqivoDiagnosticsProvider();
        UmbfyDiagnosticsSnapshot snapshot = await provider.GetSnapshotAsync();

        Assert.True(provider.HasDiagnostics);
        Assert.Equal(InqivoConstants.PackageId, snapshot.PackageId);
        Assert.Equal(InqivoConstants.PackageName, snapshot.PackageName);
        Assert.Equal(
            new[] { "package.version", "foundation.status" },
            snapshot.Entries.Select(entry => entry.Key).ToArray());
        Assert.All(snapshot.Entries, entry => Assert.Equal(UmbfyDiagnosticsSensitivity.Public, entry.Sensitivity));
        Assert.Equal(UmbfyPackageVersion.FromType(typeof(InqivoModule)), snapshot.Entries[0].Value);
        Assert.Contains("Registration only", snapshot.Entries[1].Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diagnostics_RespectsCancellation()
    {
        var provider = new InqivoDiagnosticsProvider();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => provider.GetSnapshotAsync(new CancellationToken(canceled: true)));
    }

    [Fact]
    public void PackageAssembly_DependsOnSharedButNotHubOrSiblingImplementations()
    {
        string[] ecosystemReferences = typeof(InqivoModule).Assembly.GetReferencedAssemblies()
            .Select(reference => reference.Name ?? string.Empty)
            .Where(name => name.StartsWith("UMBFY.", StringComparison.Ordinal))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(new[] { "UMBFY.Umbraco.Shared" }, ecosystemReferences);
    }
}
