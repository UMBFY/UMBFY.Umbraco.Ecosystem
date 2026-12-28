using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using IndexNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using ImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Impact.DependencyImpactService>;
using SafeDeleteImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteImpactQuery>;
using SafeDeleteServiceNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteService>;
using BootstrapNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.ContentGuardIndexBootstrap>;
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

/// <summary>
/// CG-10: existing-site install must discover references via bootstrap rebuild only —
/// zero ContentSaved/ContentPublished/IndexSource calls after package start.
/// </summary>
public sealed class ExistingSiteBootstrapTests
{
    private static readonly Guid Contact = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Home = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MediaAsset = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MediaSource = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid BlockTypeKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task ExistingSite_ZeroSaves_BootstrapIndexesAllReferenceKinds()
    {
        var preExisting = BuildExistingSiteSources().ToArray();
        Assert.True(preExisting.Length >= 20, "Representative existing-site dataset required");

        var store = new InMemoryDependencyIndexStore();
        var enumerator = new FixedBatchEnumerator(preExisting);
        var index = CreateIndex(store, enumerator);
        var bootstrap = new ContentGuardIndexBootstrap(
            NoOpContentGuardIndexSchemaInitializer.Instance,
            store,
            index,
            FixedRunReadiness.Instance,
            FixedProbe.Populated,
            BootstrapNullLogger.Instance);

        // Install/start Content Guard — bootstrap only; no ContentSaved/Publish path.
        await bootstrap.RunAsync();

        Assert.Equal(1, enumerator.EnumerateCalls);

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.Null(diagnostics.LastError);
        Assert.NotNull(diagnostics.LastRebuildCompletedUtc);
        Assert.Equal(preExisting.Length, diagnostics.SourceCount);
        Assert.True(diagnostics.EdgeCount >= 4);

        var metadata = new FakeResolver(keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    WhereUsedSourceKind.Content,
                    key == Contact ? "Contact" : key == Home ? "Home" : key == MediaSource ? "MediaSource" : "Item",
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string>());
            }

            return map;
        });
        var auth = new AllowAllAuth();
        var whereUsed = new WhereUsedService(index, metadata, auth);

        var aboutRefs = await whereUsed.GetWhereUsedAsync(
            About,
            DependencyTargetKind.Content,
            WhereUsedQueryOptions.Create(0, 50),
            FakeUser.Instance);
        var aboutKeys = aboutRefs.Items.Select(i => i.SourceKey).ToHashSet();
        Assert.Contains(Contact, aboutKeys);
        Assert.Contains(Home, aboutKeys);

        var mediaRefs = await whereUsed.GetWhereUsedAsync(
            MediaAsset,
            DependencyTargetKind.Media,
            WhereUsedQueryOptions.Create(0, 25),
            FakeUser.Instance);
        Assert.Contains(mediaRefs.Items, i => i.SourceKey == MediaSource);

        var options = new TestOptionsMonitor(new ContentGuardOptions
        {
            Enabled = true,
            SafeDelete = new SafeDeleteOptions
            {
                Enabled = true,
                Policy = SafeDeletePolicyMode.RequireConfirmation,
                ConfirmationTtlSeconds = 300,
                VisibleTake = 25,
            },
        });
        var safeDelete = new SafeDeleteService(
            new SafeDeleteImpactQuery(index, metadata, auth, SafeDeleteImpactNullLogger.Instance),
            new ContentGuardPolicyEvaluator(),
            TestEffectivePolicy.Licensed,
            new MemorySafeDeleteConfirmationStore(options),
            options,
            SafeDeleteServiceNullLogger.Instance);
        var safe = await safeDelete.EvaluateAsync(About, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.RequiresConfirmation, safe.Decision);

        var impact = await new DependencyImpactService(
                index,
                new DependencyTargetStateResolver(metadata),
                new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
                EmptyDependencyLanguageFallbackMap.Instance,
                metadata,
                auth,
                new DependencyImpactRiskClassifier(),
                options,
                ImpactNullLogger.Instance)
            .QueryAsync(
                DependencyImpactQueryOptions.Create(About, DependencyTargetKind.Content),
                FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.Success, impact.Status);
        Assert.Contains(impact.Items, i => i.SourceKey == Contact || i.SourceKey == Home);

        // Restart must not rebuild again when Ready with sources.
        var restartEnum = new FixedBatchEnumerator(preExisting);
        var restartIndex = CreateIndex(store, restartEnum);
        var restartBootstrap = new ContentGuardIndexBootstrap(
            NoOpContentGuardIndexSchemaInitializer.Instance,
            store,
            restartIndex,
            FixedRunReadiness.Instance,
            FixedProbe.Populated,
            BootstrapNullLogger.Instance);
        await restartBootstrap.RunAsync();
        Assert.Equal(0, restartEnum.EnumerateCalls);
    }

    [Fact]
    public void ExistingSite_BootstrapUsesSharedScannerPipeline_NotLifecycleNotifications()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/ContentGuardIndexBootstrap.cs"));
        Assert.Contains("RebuildAsync", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ContentSavedNotification", source, StringComparison.Ordinal);
        Assert.DoesNotContain("ContentPublishedNotification", source, StringComparison.Ordinal);

        var enumeratorSource = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/UmbracoDependencyIndexContentEnumerator.cs"));
        Assert.Contains("GetPagedDescendants", enumeratorSource, StringComparison.Ordinal);
        Assert.Contains("Constants.System.Root", enumeratorSource, StringComparison.Ordinal);
        Assert.Contains("DefaultRebuildBatchSize", enumeratorSource, StringComparison.Ordinal);
        Assert.Contains("GetById", enumeratorSource, StringComparison.Ordinal);
        Assert.Contains("IContentServiceBase", enumeratorSource, StringComparison.Ordinal);
    }

    [Fact]
    public void Composer_RegistersSiteProbeAndAdminAccess()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Composers/ContentGuardComposer.cs"));
        Assert.Contains("IContentGuardIndexableSiteProbe", source, StringComparison.Ordinal);
        Assert.Contains("UmbracoContentGuardIndexableSiteProbe", source, StringComparison.Ordinal);
        Assert.Contains("IContentGuardIndexAdminAccess", source, StringComparison.Ordinal);
    }

    private static IEnumerable<DependencyScanRequest> BuildExistingSiteSources()
    {
        yield return new DependencyScanRequest(
            Contact,
            [
                new DependencyScanProperty(
                    "contentPicker",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [
                        new DependencyScanValue("en-US", About.ToString("D")),
                        new DependencyScanValue("da-DK", About.ToString("D")),
                    ]),
                new DependencyScanProperty(
                    "link",
                    Constants.PropertyEditors.Aliases.MultiUrlPicker,
                    [new DependencyScanValue(null, LinkJson(About))]),
                new DependencyScanProperty(
                    "body",
                    Constants.PropertyEditors.Aliases.RichText,
                    [new DependencyScanValue(null, TipTapLocalLink(About))]),
            ]);

        yield return new DependencyScanRequest(
            Home,
            [
                new DependencyScanProperty(
                    "grid",
                    Constants.PropertyEditors.Aliases.BlockGrid,
                    [
                        new DependencyScanValue(
                            null,
                            ModernGrid(
                                Property("cta", Constants.PropertyEditors.Aliases.ContentPicker, About.ToString("D")),
                                Property("link", Constants.PropertyEditors.Aliases.MultiUrlPicker, LinkJson(About)),
                                Property("body", Constants.PropertyEditors.Aliases.RichText, TipTapLocalLink(About)))),
                    ]),
            ]);

        yield return new DependencyScanRequest(
            MediaSource,
            [
                new DependencyScanProperty(
                    "image",
                    Constants.PropertyEditors.Aliases.MediaPicker3,
                    [new DependencyScanValue(null, MediaJson(MediaAsset))]),
            ]);

        for (var i = 0; i < 25; i++)
        {
            var source = Guid.Parse($"44444444-4444-4444-4444-{i:D12}");
            yield return new DependencyScanRequest(
                source,
                [
                    new DependencyScanProperty(
                        "cta",
                        Constants.PropertyEditors.Aliases.ContentPicker,
                        [new DependencyScanValue(null, About.ToString("D"))]),
                ]);
        }
    }

    private static DependencyIndex CreateIndex(
        InMemoryDependencyIndexStore store,
        IDependencyIndexContentEnumerator enumerator) =>
        new(
            new DependencyEngine(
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
                NullLogger<DependencyEngine>.Instance),
            store,
            enumerator,
            IndexNullLogger.Instance);

    private static string LinkJson(Guid target) =>
        JsonSerializer.Serialize(new[]
        {
            new { name = "About", udi = $"umb://document/{target:N}" },
        });

    private static string MediaJson(Guid mediaKey) =>
        JsonSerializer.Serialize(new[]
        {
            new
            {
                key = Guid.NewGuid().ToString(),
                mediaKey = mediaKey.ToString(),
                mediaTypeAlias = "Image",
                crops = Array.Empty<object>(),
            },
        });

    private static string TipTapLocalLink(Guid target) =>
        JsonSerializer.Serialize(new
        {
            type = "doc",
            content = new object[]
            {
                new
                {
                    type = "paragraph",
                    content = new object[]
                    {
                        new
                        {
                            type = "text",
                            text = "About",
                            marks = new object[]
                            {
                                new
                                {
                                    type = "umbLink",
                                    attrs = new
                                    {
                                        type = "document",
                                        href = $"/{{localLink:{target}}}",
                                    },
                                },
                            },
                        },
                    },
                },
            },
        });

    private static string ModernGrid(params object[] properties) =>
        JsonSerializer.Serialize(new
        {
            layout = new { },
            contentData = new[]
            {
                new
                {
                    contentTypeKey = BlockTypeKey,
                    key = Guid.NewGuid(),
                    values = properties,
                },
            },
        });

    private static object Property(string alias, string editorAlias, object? value) =>
        new
        {
            alias,
            editorAlias,
            culture = (string?)null,
            segment = (string?)null,
            value,
        };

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

    private sealed class FixedProbe(bool hasSources) : IContentGuardIndexableSiteProbe
    {
        public static FixedProbe Populated { get; } = new(true);
        public bool HasIndexableSources() => hasSources;
    }

    private sealed class FixedRunReadiness : IContentGuardUmbracoHostReadiness
    {
        public static FixedRunReadiness Instance { get; } = new();
        public global::Umbraco.Cms.Core.RuntimeLevel Level => global::Umbraco.Cms.Core.RuntimeLevel.Run;
        public bool IsReadyForPackageInitialization => true;
    }

    private sealed class FixedBatchEnumerator(IReadOnlyList<DependencyScanRequest> requests)
        : IDependencyIndexContentEnumerator
    {
        public int EnumerateCalls { get; private set; }

        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            EnumerateCalls++;
            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
                yield return request;
            }
        }
    }

    private sealed class FakeResolver(
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> resolve)
        : IWhereUsedSourceResolver
    {
        public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
            IReadOnlyCollection<Guid> sourceKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(resolve(sourceKeys));

        public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
            Guid targetKey,
            WhereUsedSourceKind expectedKind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<(bool, WhereUsedSourceKind?)>((true, expectedKind));
    }

    private sealed class AllowAllAuth : IWhereUsedAuthorizationService
    {
        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}
