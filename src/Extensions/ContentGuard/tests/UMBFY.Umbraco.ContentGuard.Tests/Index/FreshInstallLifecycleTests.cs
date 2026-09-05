using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Notifications;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

/// <summary>
/// Protects the fresh-database / pre-Umbraco-install startup path.
/// Content Guard must not invoke KeyValue/Upgrader before RuntimeLevel.Run.
/// </summary>
public sealed class FreshInstallLifecycleTests
{
    [Theory]
    [InlineData(RuntimeLevel.Unknown)]
    [InlineData(RuntimeLevel.BootFailed)]
    [InlineData(RuntimeLevel.Install)]
    [InlineData(RuntimeLevel.Upgrade)]
    public async Task SchemaInitializer_DoesNotRequireUmbracoServices_WhenNotRun(RuntimeLevel level)
    {
        // Dependencies are null on purpose: EnsureAsync must return before touching them.
        var initializer = new ContentGuardIndexSchemaInitializer(
            migrationPlanExecutor: null!,
            scopeProvider: null!,
            keyValueService: null!,
            hostReadiness: new FixedReadiness(level),
            logger: NullLogger<ContentGuardIndexSchemaInitializer>.Instance);

        var ex = await Record.ExceptionAsync(() => initializer.EnsureAsync());
        Assert.Null(ex);
    }

    [Fact]
    public async Task SchemaInitializer_InvokesUpgraderPath_WhenRun_WithNullServices_FailsAsRealFailure()
    {
        // Once Run, EnsureAsync proceeds into Upgrader and must surface a real failure
        // (not silently defer). Null services prove the readiness gate opened.
        var initializer = new ContentGuardIndexSchemaInitializer(
            migrationPlanExecutor: null!,
            scopeProvider: null!,
            keyValueService: null!,
            hostReadiness: new FixedReadiness(RuntimeLevel.Run),
            logger: NullLogger<ContentGuardIndexSchemaInitializer>.Instance);

        await Assert.ThrowsAnyAsync<Exception>(() => initializer.EnsureAsync());
    }

    [Fact]
    public async Task BootstrapHandler_DoesNotStartBootstrap_WhenUmbracoNotReady()
    {
        var bootstrap = new TrackingBootstrap();
        var services = new ServiceCollection();
        services.AddSingleton<IContentGuardIndexBootstrap>(bootstrap);
        services.AddSingleton<IContentGuardUmbracoHostReadiness>(new FixedReadiness(RuntimeLevel.Install));
        await using var provider = services.BuildServiceProvider();

        var handler = new ContentGuardIndexBootstrapHandler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new FixedReadiness(RuntimeLevel.Install),
            NullLogger<ContentGuardIndexBootstrapHandler>.Instance);

        await handler.HandleAsync(new UmbracoApplicationStartedNotification(false), CancellationToken.None);
        await Task.Delay(150);

        Assert.Equal(0, bootstrap.Calls);
    }

    [Fact]
    public async Task Bootstrap_DefersWithoutSchema_WhenNotReady()
    {
        var schema = new CountingSchema();
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "pre-install");

        var bootstrap = new ContentGuardIndexBootstrap(
            schema,
            store,
            index: null!,
            hostReadiness: new FixedReadiness(RuntimeLevel.Install),
            logger: NullLogger<ContentGuardIndexBootstrap>.Instance);

        await bootstrap.RunAsync();

        Assert.Equal(0, schema.Calls);
        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.Equal("pre-install", diagnostics.LastError);
        Assert.Null(diagnostics.LastRebuildCompletedUtc);
        Assert.False(diagnostics.IsHealthy);
    }

    [Fact]
    public void HostReadiness_IsReadyOnlyAtRun()
    {
        Assert.False(new FixedReadiness(RuntimeLevel.Install).IsReadyForPackageInitialization);
        Assert.False(new FixedReadiness(RuntimeLevel.Upgrade).IsReadyForPackageInitialization);
        Assert.True(new FixedReadiness(RuntimeLevel.Run).IsReadyForPackageInitialization);
    }

    [Fact]
    public void Composer_RegistersHostReadiness()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Composers/ContentGuardComposer.cs"));
        Assert.Contains("IContentGuardUmbracoHostReadiness", source, StringComparison.Ordinal);
        Assert.Contains("ContentGuardUmbracoHostReadiness", source, StringComparison.Ordinal);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }

    private sealed class FixedReadiness(RuntimeLevel level) : IContentGuardUmbracoHostReadiness
    {
        public RuntimeLevel Level { get; } = level;
        public bool IsReadyForPackageInitialization => Level == RuntimeLevel.Run;
    }

    private sealed class TrackingBootstrap : IContentGuardIndexBootstrap
    {
        public int Calls { get; private set; }

        public Task RunAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed class CountingSchema : IContentGuardIndexSchemaInitializer
    {
        public int Calls { get; private set; }

        public Task EnsureAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }
}
