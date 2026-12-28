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
using IOFile = System.IO.File;
using IndexNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using ImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Impact.DependencyImpactService>;
using SafeDeleteImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteImpactQuery>;
using SafeDeleteServiceNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteService>;
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

/// <summary>
/// CG-10: after rebuild/bootstrap, Where Used must see the same inbound graph as Impact
/// without any ContentSaved/ContentPublished of the source.
/// </summary>
public sealed class RebuildWhereUsedInvariantTests
{
    private static readonly Guid Contact = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MediaAsset = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MediaSource = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid BlockTypeKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task Rebuild_ContactToAbout_WhereUsedMatchesImpact_WithoutResave()
    {
        var store = new InMemoryDependencyIndexStore();
        var sources = new[]
        {
            ContentPicker(Contact, About),
            MultiUrl(Contact, About, propertyAlias: "link"),
            RichText(Contact, About, propertyAlias: "body"),
        };
        // Deduplicate Contact into one scan request with all properties.
        var contact = new DependencyScanRequest(
            Contact,
            sources.SelectMany(s => s.Properties).ToList());
        var index = CreateIndex(store, new FixedEnumerator([contact]));

        var rebuild = await index.RebuildAsync();
        Assert.Equal(1, rebuild.SourcesScanned);
        Assert.Equal(0, rebuild.SourcesFailed);
        Assert.True(rebuild.EdgesWritten >= 1);

        // Strong reverse/forward invariant — no lifecycle save.
        var outbound = await index.GetDependenciesFromAsync(Contact);
        Assert.Contains(outbound, e => e.TargetKey == About);
        var inbound = await index.GetDependentsOfAsync(About);
        Assert.Contains(inbound, e => e.SourceKey == Contact);

        var paged = await index.GetDependentsOfPagedAsync(About, 0, 25);
        Assert.Contains(paged.Items, e => e.SourceKey == Contact);
        Assert.True(paged.Total >= 1);

        var distinct = await index.GetDistinctDependentSourceKeysAsync(About);
        Assert.Contains(Contact, distinct);

        var metadata = new FakeResolver(Published("Contact"));
        var auth = new AllowAllAuth();
        var whereUsed = new WhereUsedService(index, metadata, auth);
        var whereUsedResult = await whereUsed.GetWhereUsedAsync(
            About,
            DependencyTargetKind.Content,
            WhereUsedQueryOptions.Create(0, 25),
            FakeUser.Instance);
        Assert.Equal(WhereUsedStatus.Success, whereUsedResult.Status);
        Assert.Contains(whereUsedResult.Items, i => i.SourceKey == Contact);
        Assert.True(whereUsedResult.Total >= 1);

        var impact = await CreateImpact(index, metadata, auth)
            .QueryAsync(
                DependencyImpactQueryOptions.Create(About, DependencyTargetKind.Content),
                FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.Success, impact.Status);
        Assert.Contains(
            impact.Items,
            i => i.Direction == ImpactDirection.Inbound && i.SourceKey == Contact);

        var safe = await CreateSafeDelete(index, metadata, auth)
            .EvaluateAsync(About, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.RequiresConfirmation, safe.Decision);
    }

    [Fact]
    public async Task Rebuild_ReferenceTypeMatrix_WhereUsedWithoutResave()
    {
        var store = new InMemoryDependencyIndexStore();
        var home = Guid.Parse("22222222-2222-2222-2222-222222222222");
        var requests = new[]
        {
            ContentPicker(Contact, About),
            new DependencyScanRequest(
                home,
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
                ]),
            new DependencyScanRequest(
                MediaSource,
                [
                    new DependencyScanProperty(
                        "image",
                        Constants.PropertyEditors.Aliases.MediaPicker3,
                        [new DependencyScanValue(null, MediaJson(MediaAsset))]),
                ]),
        };
        var index = CreateIndex(store, new FixedEnumerator(requests));
        await index.RebuildAsync();

        var metadata = new FakeResolver(keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    key == MediaSource ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content,
                    key == Contact ? "Contact" : key == home ? "Home" : "MediaSource",
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string>());
            }

            return map;
        });
        var whereUsed = new WhereUsedService(index, metadata, new AllowAllAuth());

        var about = await whereUsed.GetWhereUsedAsync(
            About, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 50), FakeUser.Instance);
        Assert.Contains(about.Items, i => i.SourceKey == Contact);
        Assert.Contains(about.Items, i => i.SourceKey == home);

        var media = await whereUsed.GetWhereUsedAsync(
            MediaAsset, DependencyTargetKind.Media, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Contains(media.Items, i => i.SourceKey == MediaSource);
    }

    [Fact]
    public async Task Rebuild_DraftSource_IsVisibleInWhereUsed()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = CreateIndex(store, new FixedEnumerator([ContentPicker(Contact, About)]));
        await index.RebuildAsync();

        var metadata = new FakeResolver(_ => new Dictionary<Guid, WhereUsedSourceMetadata>
        {
            [Contact] = new(
                Contact,
                WhereUsedSourceKind.Content,
                "Contact",
                "page",
                WhereUsedSourceState.Draft,
                new Dictionary<string, string> { ["cta"] = "CTA" }),
        });
        var result = await new WhereUsedService(index, metadata, new AllowAllAuth())
            .GetWhereUsedAsync(About, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        var item = Assert.Single(result.Items);
        Assert.Equal(Contact, item.SourceKey);
        Assert.Equal(WhereUsedSourceState.Draft, item.PublishedState);
    }

    [Fact]
    public void ContentPropertyMapper_PrefersPublishedWhenEditedEmpty()
    {
        var source = IOFile.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Engine/ContentPropertyMapper.cs"));
        Assert.Contains("CoalesceRaw", source, StringComparison.Ordinal);
        Assert.Contains("IsMeaningful", source, StringComparison.Ordinal);
        Assert.Contains("v.EditedValue", source, StringComparison.Ordinal);
        Assert.Contains("v.PublishedValue", source, StringComparison.Ordinal);
        // Empty edited must not mask published during rebuild.
        Assert.Contains("IsMeaningful(edited)", source, StringComparison.Ordinal);
        Assert.Contains("IsMeaningful(published)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Enumerator_RehydratesEntitiesByKey_BeforeMapping()
    {
        var source = IOFile.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/UmbracoDependencyIndexContentEnumerator.cs"));
        Assert.Contains("GetById", source, StringComparison.Ordinal);
        Assert.Contains("IContentServiceBase", source, StringComparison.Ordinal);
        Assert.Contains("ContentPropertyMapper.Map", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NPocoStore_DoesNotFetchBareGuidColumns()
    {
        var source = IOFile.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/Persistence/NPocoDependencyIndexStore.cs"));
        Assert.DoesNotContain("Fetch<Guid>", source, StringComparison.Ordinal);
        Assert.Contains("GuidKeyDto", source, StringComparison.Ordinal);
    }

    private static DependencyImpactService CreateImpact(
        IDependencyIndex index,
        IWhereUsedSourceResolver metadata,
        IWhereUsedAuthorizationService auth)
    {
        var options = new TestOptionsMonitor(new ContentGuardOptions { Enabled = true });
        return new DependencyImpactService(
            index,
            new DependencyTargetStateResolver(metadata),
            new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
            EmptyDependencyLanguageFallbackMap.Instance,
            metadata,
            auth,
            new DependencyImpactRiskClassifier(),
            options,
            ImpactNullLogger.Instance);
    }

    private static SafeDeleteService CreateSafeDelete(
        IDependencyIndex index,
        IWhereUsedSourceResolver metadata,
        IWhereUsedAuthorizationService auth)
    {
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
        return new SafeDeleteService(
            new SafeDeleteImpactQuery(index, metadata, auth, SafeDeleteImpactNullLogger.Instance),
            new ContentGuardPolicyEvaluator(),
            TestEffectivePolicy.Licensed,
            new MemorySafeDeleteConfirmationStore(options),
            options,
            SafeDeleteServiceNullLogger.Instance);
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

    private static DependencyScanRequest ContentPicker(Guid source, Guid target) =>
        new(
            source,
            [
                new DependencyScanProperty(
                    "cta",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [new DependencyScanValue(null, target.ToString("D"))]),
            ]);

    private static DependencyScanRequest MultiUrl(Guid source, Guid target, string propertyAlias) =>
        new(
            source,
            [
                new DependencyScanProperty(
                    propertyAlias,
                    Constants.PropertyEditors.Aliases.MultiUrlPicker,
                    [new DependencyScanValue(null, LinkJson(target))]),
            ]);

    private static DependencyScanRequest RichText(Guid source, Guid target, string propertyAlias) =>
        new(
            source,
            [
                new DependencyScanProperty(
                    propertyAlias,
                    Constants.PropertyEditors.Aliases.RichText,
                    [new DependencyScanValue(null, TipTapLocalLink(target))]),
            ]);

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

    private static Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> Published(
        string name) =>
        keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    WhereUsedSourceKind.Content,
                    name,
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string> { ["cta"] = "CTA" });
            }

            return map;
        };

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (IOFile.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }

    private sealed class FixedEnumerator(IReadOnlyList<DependencyScanRequest> requests)
        : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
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
