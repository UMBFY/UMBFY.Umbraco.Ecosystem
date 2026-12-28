using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

/// <summary>
/// Protects the fresh-database / pre-Umbraco-install startup path.
/// Content Guard must not invoke KeyValue/Upgrader before RuntimeLevel.Run,
/// and must still bootstrap once Run is reached after a deferred install start.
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

    /// <summary>On SQLite a transaction that reads first can wait for good once another package has written.</summary>
    [Fact]
    public async Task SchemaInitializer_TakesTheWriteLock_BeforeItReadsAnything()
    {
        var calls = new List<string>();
        var scope = Recorder.Create<ICoreScope>(calls);
        var initializer = new ContentGuardIndexSchemaInitializer(
            Recorder.Create<IMigrationPlanExecutor>(calls),
            Recorder.Create<ICoreScopeProvider>(calls, scope),
            Recorder.Create<IKeyValueService>(calls),
            new FixedReadiness(RuntimeLevel.Run),
            NullLogger<ContentGuardIndexSchemaInitializer>.Instance);

        // The stand-ins run no migration, so the call itself may fail after the part that matters here.
        await Record.ExceptionAsync(() => initializer.EnsureAsync());

        Assert.Equal(["CreateCoreScope", "EagerWriteLock"], calls.Take(2));
        Assert.Contains("GetValue", calls);
    }

    [Fact]
    public async Task BootstrapHandler_DoesNotBootstrapImmediately_WhenUmbracoNotReady()
    {
        var bootstrap = new TrackingBootstrap();
        var readiness = new MutableReadiness(RuntimeLevel.Install);
        await using var provider = BuildProvider(bootstrap, readiness);
        var lifetime = new TestHostLifetime();
        var scheduler = new ContentGuardIndexBootstrapScheduler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            lifetime,
            NullLogger<ContentGuardIndexBootstrapScheduler>.Instance);

        var handler = new ContentGuardIndexBootstrapHandler(scheduler);
        await handler.HandleAsync(new UmbracoApplicationStartedNotification(false), CancellationToken.None);
        await Task.Delay(150);

        Assert.Equal(0, bootstrap.Calls);
        lifetime.Stop();
    }

    [Fact]
    public async Task BootstrapScheduler_RunsOnceReady_AfterDeferredInstall()
    {
        var bootstrap = new TrackingBootstrap();
        var readiness = new MutableReadiness(RuntimeLevel.Install);
        await using var provider = BuildProvider(bootstrap, readiness);
        var lifetime = new TestHostLifetime();
        var scheduler = new ContentGuardIndexBootstrapScheduler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            lifetime,
            NullLogger<ContentGuardIndexBootstrapScheduler>.Instance);

        scheduler.Schedule();
        await Task.Delay(100);
        Assert.Equal(0, bootstrap.Calls);

        readiness.Level = RuntimeLevel.Run;
        await WaitForAsync(() => bootstrap.Calls > 0, TimeSpan.FromSeconds(5));

        Assert.Equal(1, bootstrap.Calls);
        lifetime.Stop();
    }

    [Fact]
    public async Task BootstrapScheduler_ScheduleIsIdempotent()
    {
        var bootstrap = new TrackingBootstrap();
        var readiness = new MutableReadiness(RuntimeLevel.Run);
        await using var provider = BuildProvider(bootstrap, readiness);
        var lifetime = new TestHostLifetime();
        var scheduler = new ContentGuardIndexBootstrapScheduler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            lifetime,
            NullLogger<ContentGuardIndexBootstrapScheduler>.Instance);

        scheduler.Schedule();
        scheduler.Schedule();
        await WaitForAsync(() => bootstrap.Calls > 0, TimeSpan.FromSeconds(5));
        await Task.Delay(100);

        Assert.Equal(1, bootstrap.Calls);
        lifetime.Stop();
    }

    [Fact]
    public async Task BootstrapHandler_SchedulesOnUnattendedInstall()
    {
        var bootstrap = new TrackingBootstrap();
        var readiness = new MutableReadiness(RuntimeLevel.Run);
        await using var provider = BuildProvider(bootstrap, readiness);
        var lifetime = new TestHostLifetime();
        var scheduler = new ContentGuardIndexBootstrapScheduler(
            provider.GetRequiredService<IServiceScopeFactory>(),
            lifetime,
            NullLogger<ContentGuardIndexBootstrapScheduler>.Instance);

        var handler = new ContentGuardIndexBootstrapHandler(scheduler);
        await handler.HandleAsync(new UnattendedInstallNotification(), CancellationToken.None);
        await WaitForAsync(() => bootstrap.Calls > 0, TimeSpan.FromSeconds(5));

        Assert.Equal(1, bootstrap.Calls);
        lifetime.Stop();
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
            siteProbe: new FixedProbe(false),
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
    public void Composer_RegistersHostReadinessAndPostInstallScheduler()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Composers/ContentGuardComposer.cs"));
        Assert.Contains("IContentGuardUmbracoHostReadiness", source, StringComparison.Ordinal);
        Assert.Contains("ContentGuardUmbracoHostReadiness", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexBootstrapScheduler", source, StringComparison.Ordinal);
        Assert.Contains("UnattendedInstallNotification", source, StringComparison.Ordinal);
    }

    private static ServiceProvider BuildProvider(TrackingBootstrap bootstrap, IContentGuardUmbracoHostReadiness readiness)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IContentGuardIndexBootstrap>(bootstrap);
        services.AddSingleton(readiness);
        return services.BuildServiceProvider();
    }

    private static async Task WaitForAsync(Func<bool> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (!condition())
        {
            if (DateTime.UtcNow - start > timeout)
                throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(50);
        }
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

    /// <summary>Stands in for an Umbraco service, notes each call, and returns the given result where it fits.</summary>
    private class Recorder : System.Reflection.DispatchProxy
    {
        private List<string> _calls = [];
        private object? _result;

        public static T Create<T>(List<string> calls, object? result = null) where T : class
        {
            T proxy = Create<T, Recorder>();
            var recorder = (Recorder)(object)proxy;
            recorder._calls = calls;
            recorder._result = result;
            return proxy;
        }

        protected override object? Invoke(System.Reflection.MethodInfo? method, object?[]? args)
        {
            _calls.Add(method!.Name);
            return method.ReturnType.IsInstanceOfType(_result) ? _result : null;
        }
    }

    private sealed class FixedReadiness(RuntimeLevel level) : IContentGuardUmbracoHostReadiness
    {
        public RuntimeLevel Level { get; } = level;
        public bool IsReadyForPackageInitialization => Level == RuntimeLevel.Run;
    }

    private sealed class FixedProbe(bool hasSources) : IContentGuardIndexableSiteProbe
    {
        public bool HasIndexableSources() => hasSources;
    }

    private sealed class MutableReadiness(RuntimeLevel level) : IContentGuardUmbracoHostReadiness
    {
        public RuntimeLevel Level { get; set; } = level;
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

    private sealed class TestHostLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => _stopped.Token;

        public void StopApplication() => Stop();

        public void Stop()
        {
            _stopping.Cancel();
            _stopped.Cancel();
        }
    }
}
