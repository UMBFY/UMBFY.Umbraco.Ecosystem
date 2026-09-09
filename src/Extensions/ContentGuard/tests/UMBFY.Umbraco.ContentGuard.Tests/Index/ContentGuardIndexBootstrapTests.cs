using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class ContentGuardIndexBootstrapTests
{
    private static readonly Guid SourceA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TargetA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Bootstrap_ClearsInstallTimeIndexingFailure_AndRebuilds()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "IndexingFailure");

        var schema = new CountingSchemaInitializer();
        var enumerator = new FixedEnumerator(Request(SourceA, TargetA));
        var index = CreateIndex(store, enumerator, schema);
        var bootstrap = CreateBootstrap(schema, store, index, FixedProbe.Empty);

        await bootstrap.RunAsync();

        Assert.True(schema.Calls >= 1);
        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.Null(diagnostics.LastError);
        Assert.NotNull(diagnostics.LastRebuildCompletedUtc);
        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task Bootstrap_ClearsStuckRebuildFlag_WhenNeverCompleted()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, "1");
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "RebuildInterrupted");

        var schema = new CountingSchemaInitializer();
        var index = CreateIndex(store, new EmptyEnumerator(), schema);
        var bootstrap = CreateBootstrap(schema, store, index, FixedProbe.Empty);

        await bootstrap.RunAsync();

        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.False(diagnostics.IsRebuilding);
        Assert.Null(diagnostics.LastError);
        Assert.NotNull(diagnostics.LastRebuildCompletedUtc);
    }

    [Fact]
    public async Task Bootstrap_SkipsRebuild_WhenAlreadyCompleted_OnEmptySite()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastRebuildUtc,
            DateTimeOffset.UtcNow.ToString("O"));

        var schema = new CountingSchemaInitializer();
        var enumerator = new CountingEnumerator();
        var index = CreateIndex(store, enumerator, schema);
        var bootstrap = CreateBootstrap(schema, store, index, FixedProbe.Empty);

        await bootstrap.RunAsync();

        Assert.Equal(1, schema.Calls);
        Assert.Equal(0, enumerator.Calls);
    }

    [Fact]
    public async Task Bootstrap_SkipsRebuild_WhenAlreadyCompleted_WithIndexedSources()
    {
        var store = new InMemoryDependencyIndexStore();
        var schema = new CountingSchemaInitializer();
        var index = CreateIndex(store, new FixedEnumerator(Request(SourceA, TargetA)), schema);
        await index.RebuildAsync();

        var enumerator = new CountingEnumerator();
        var index2 = CreateIndex(store, enumerator, schema);
        var bootstrap = CreateBootstrap(schema, store, index2, FixedProbe.Populated);

        await bootstrap.RunAsync();

        Assert.Equal(0, enumerator.Calls);
        Assert.Single(await index2.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task Bootstrap_Defers_WhenUmbracoNotReady_WithoutTouchingSchema()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "IndexingFailure");
        var schema = new CountingSchemaInitializer();
        var index = CreateIndex(store, new EmptyEnumerator(), schema);
        var bootstrap = new ContentGuardIndexBootstrap(
            schema,
            store,
            index,
            FixedContentGuardUmbracoHostReadiness.Install,
            FixedProbe.Empty,
            NullLogger<ContentGuardIndexBootstrap>.Instance);

        await bootstrap.RunAsync();

        Assert.Equal(0, schema.Calls);
        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.Equal("IndexingFailure", diagnostics.LastError);
        Assert.Null(diagnostics.LastRebuildCompletedUtc);
    }

    [Fact]
    public async Task Bootstrap_ForcesRecovery_WhenEmptyReady_OnPopulatedSite()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastRebuildUtc,
            DateTimeOffset.UtcNow.ToString("O"));
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastSuccessUtc,
            DateTimeOffset.UtcNow.ToString("O"));

        var schema = new CountingSchemaInitializer();
        var enumerator = new FixedEnumerator(Request(SourceA, TargetA));
        var index = CreateIndex(store, enumerator, schema);
        var bootstrap = CreateBootstrap(schema, store, index, FixedProbe.Populated);

        await bootstrap.RunAsync();

        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.Null(diagnostics.LastError);
        Assert.Equal(1, diagnostics.SourceCount);
        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task Bootstrap_MarksFailed_WhenEmptyScan_OnPopulatedSite()
    {
        var store = new InMemoryDependencyIndexStore();
        var schema = new CountingSchemaInitializer();
        var index = CreateIndex(store, new EmptyEnumerator(), schema);
        var bootstrap = CreateBootstrap(schema, store, index, FixedProbe.Populated);

        await bootstrap.RunAsync();

        var diagnostics = await store.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsHealthy);
        Assert.Equal("RebuildEmptyOnPopulatedSite", diagnostics.LastError);
        Assert.Null(diagnostics.LastSuccessfulIndexUtc);
        Assert.NotNull(diagnostics.LastRebuildCompletedUtc);
    }

    [Fact]
    public async Task EmptyNeverBootstrappedIndex_IsNotTrusted()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = CreateIndex(store, new EmptyEnumerator(), new CountingSchemaInitializer());
        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsHealthy);
        Assert.Equal(0, diagnostics.EdgeCount);
    }

    [Fact]
    public async Task IndexOperations_EnsureSchemaFirst()
    {
        var schema = new CountingSchemaInitializer();
        var index = CreateIndex(new InMemoryDependencyIndexStore(), new EmptyEnumerator(), schema);
        await index.GetDiagnosticsAsync();
        await index.IndexSourceAsync(Request(SourceA, TargetA));
        Assert.True(schema.Calls >= 2);
    }

    [Theory]
    [InlineData(true, 0, 0, true)]
    [InlineData(false, 0, 0, false)]
    [InlineData(true, 1, 1, false)]
    public void NeedsBootstrapRebuild_EmptyIndexDependsOnSiteProbe(
        bool siteHasSources,
        int sourceCount,
        int edgeCount,
        bool expected)
    {
        var diagnostics = new DependencyIndexDiagnostics
        {
            LastRebuildCompletedUtc = DateTimeOffset.UtcNow,
            LastSuccessfulIndexUtc = DateTimeOffset.UtcNow,
            SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
            SourceCount = sourceCount,
            EdgeCount = edgeCount,
            IsHealthy = true,
        };

        Assert.Equal(expected, ContentGuardIndexBootstrap.NeedsBootstrapRebuild(diagnostics, siteHasSources));
    }

    private static ContentGuardIndexBootstrap CreateBootstrap(
        IContentGuardIndexSchemaInitializer schema,
        IDependencyIndexStore store,
        IDependencyIndex index,
        IContentGuardIndexableSiteProbe probe) =>
        new(
            schema,
            store,
            index,
            FixedContentGuardUmbracoHostReadiness.Run,
            probe,
            NullLogger<ContentGuardIndexBootstrap>.Instance);

    private static DependencyIndex CreateIndex(
        InMemoryDependencyIndexStore store,
        IDependencyIndexContentEnumerator enumerator,
        IContentGuardIndexSchemaInitializer schema)
    {
        var engine = new DependencyEngine(
            [
                new ContentPickerScanner(),
                new MultiNodeTreePickerScanner(),
                new MultiUrlPickerScanner(),
                new MediaPickerScanner(),
                new BlockListScanner(),
                new BlockGridScanner(),
                new RichTextScanner(),
            ],
            new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance);

        return new DependencyIndex(
            engine,
            store,
            enumerator,
            NullLogger<DependencyIndex>.Instance,
            schemaInitializer: schema);
    }

    private static DependencyScanRequest Request(Guid source, Guid target) =>
        new(
            source,
            [
                new DependencyScanProperty(
                    "cta",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [new DependencyScanValue(null, target.ToString("D"))]),
            ]);

    private sealed class FixedProbe(bool hasSources) : IContentGuardIndexableSiteProbe
    {
        public static FixedProbe Empty { get; } = new(false);
        public static FixedProbe Populated { get; } = new(true);
        public bool HasIndexableSources() => hasSources;
    }

    private sealed class FixedContentGuardUmbracoHostReadiness : IContentGuardUmbracoHostReadiness
    {
        public static FixedContentGuardUmbracoHostReadiness Run { get; } = new(global::Umbraco.Cms.Core.RuntimeLevel.Run);
        public static FixedContentGuardUmbracoHostReadiness Install { get; } = new(global::Umbraco.Cms.Core.RuntimeLevel.Install);

        private FixedContentGuardUmbracoHostReadiness(global::Umbraco.Cms.Core.RuntimeLevel level) => Level = level;
        public global::Umbraco.Cms.Core.RuntimeLevel Level { get; }
        public bool IsReadyForPackageInitialization => Level == global::Umbraco.Cms.Core.RuntimeLevel.Run;
    }

    private sealed class CountingSchemaInitializer : IContentGuardIndexSchemaInitializer
    {
        public int Calls { get; private set; }

        public Task EnsureAsync(CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class CountingEnumerator : IDependencyIndexContentEnumerator
    {
        public int Calls { get; private set; }

        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Calls++;
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class FixedEnumerator(DependencyScanRequest request) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return request;
        }
    }
}
