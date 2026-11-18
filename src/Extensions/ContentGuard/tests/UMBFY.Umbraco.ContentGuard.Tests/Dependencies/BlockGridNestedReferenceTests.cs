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
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

/// <summary>
/// CG-09.3: modern Block Grid values[] nested pickers/links/RTE feed the shared index.
/// </summary>
public sealed class BlockGridNestedReferenceTests
{
    private static readonly Guid Source = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid AnotherPage = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid BlockTypeKey = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public void ModernBlockGrid_ContentPicker_DiscoversEdge()
    {
        var engine = CreateEngine();
        var result = engine.Analyze(Request(ModernGrid(
            Property("cta", Constants.PropertyEditors.Aliases.ContentPicker, About.ToString()))));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
        Assert.Contains("cta", dep.Path.ToString());
    }

    [Fact]
    public void ModernBlockGrid_MultiUrlPicker_DiscoversEdge()
    {
        var linkJson = JsonSerializer.Serialize(new[]
        {
            new { name = "About", udi = $"umb://document/{About:N}" },
        });
        var result = CreateEngine().Analyze(Request(ModernGrid(
            Property("link", Constants.PropertyEditors.Aliases.MultiUrlPicker, linkJson))));

        Assert.Equal(About, Assert.Single(result.Dependencies).Target.Key);
    }

    [Fact]
    public void ModernBlockGrid_MultiUrlPicker_NullUnique_IgnoresInvalid_KeepsValid()
    {
        // Nested pageComponents-style Multi URL Picker values can include unique:null (U17.6.x).
        var linkJson = $$"""
            [
              { "unique": "{{About}}" },
              { "unique": null },
              { "unique": "{{AnotherPage}}" }
            ]
            """;

        var result = CreateEngine().Analyze(Request(ModernGrid(
            Property("footerLinks", Constants.PropertyEditors.Aliases.MultiUrlPicker, linkJson))));

        Assert.True(result.Diagnostics.IsDefaultOrEmpty
            || !result.Diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error));
        Assert.Equal(2, result.Dependencies.Length);
        Assert.Contains(result.Dependencies, d => d.Target.Key == About);
        Assert.Contains(result.Dependencies, d => d.Target.Key == AnotherPage);
    }

    [Fact]
    public void ModernBlockGrid_NestedRte_DiscoversEdge()
    {
        var rte = TipTapLocalLink(About);
        var result = CreateEngine().Analyze(Request(ModernGrid(
            Property("body", Constants.PropertyEditors.Aliases.RichText, rte))));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(About, dep.Target.Key);
        Assert.Equal(DependencyType.RichTextLink, dep.Type);
    }

    [Fact]
    public void LegacyBlockGrid_StillWorksWithoutValuesArray()
    {
        var schema = new TestElementPropertySchema()
            .With("hero", "cta", Constants.PropertyEditors.Aliases.ContentPicker);
        var json = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "hero",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["cta"] = About.ToString(),
                },
            },
        });

        var result = CreateEngine(schema).Analyze(Request(json));
        Assert.Equal(About, Assert.Single(result.Dependencies).Target.Key);
    }

    [Fact]
    public async Task Index_NestedPickerAddedRemovedReplaced()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(ModernGrid(
            Property("cta", Constants.PropertyEditors.Aliases.ContentPicker, About.ToString()))));
        Assert.Single(await index.GetDependentsOfAsync(About));

        await index.IndexSourceAsync(Request(ModernGrid()));
        Assert.Empty(await index.GetDependentsOfAsync(About));

        await index.IndexSourceAsync(Request(ModernGrid(
            Property("cta", Constants.PropertyEditors.Aliases.ContentPicker, AnotherPage.ToString()))));
        Assert.Empty(await index.GetDependentsOfAsync(About));
        Assert.Single(await index.GetDependentsOfAsync(AnotherPage));
    }

    [Fact]
    public async Task NestedReference_SurfacesInWhereUsed_SafeDelete_AndImpact()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = new DependencyIndex(
            CreateEngine(),
            store,
            new EmptyEnumerator(),
            IndexNullLogger.Instance);

        await index.IndexSourceAsync(Request(ModernGrid(
            Property("cta", Constants.PropertyEditors.Aliases.ContentPicker, About.ToString()))));

        var metadata = new FakeResolver(keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    WhereUsedSourceKind.Content,
                    key == Source ? "Contact" : key == About ? "About" : "Item",
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string> { ["grid"] = "Main Content" });
            }
            return map;
        });
        var auth = new AllowAllAuth();

        var whereUsed = await new WhereUsedService(index, metadata, auth)
            .GetWhereUsedAsync(About, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        var whereItem = Assert.Single(whereUsed.Items);
        Assert.Equal(Source, whereItem.SourceKey);
        Assert.Equal("Contact", whereItem.SourceName);
        Assert.Equal("grid", whereItem.PropertyAlias);
        Assert.DoesNotContain("contentData[", whereItem.DependencyPathDisplay ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("item (0)", whereItem.DependencyPathDisplay ?? string.Empty, StringComparison.OrdinalIgnoreCase);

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
        Assert.Contains(safe.VisibleItems, i => i.SourceKey == Source);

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

        Assert.Contains(impact.Items, i =>
            i.Direction == ImpactDirection.Inbound
            && i.SourceKey == Source
            && i.PropertyAlias == "grid");
    }

    private static DependencyEngine CreateEngine(IElementPropertySchema? schema = null) =>
        new(
            [
                new ContentPickerScanner(),
                new MultiNodeTreePickerScanner(),
                new MultiUrlPickerScanner(),
                new MediaPickerScanner(),
                new BlockListScanner(),
                new BlockGridScanner(),
                new RichTextScanner(),
            ],
            schema ?? new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance);

    private static DependencyIndex CreateIndex() =>
        new(CreateEngine(), new InMemoryDependencyIndexStore(), new EmptyEnumerator(), IndexNullLogger.Instance);

    private static DependencyScanRequest Request(string gridJson) =>
        new(
            Source,
            [
                new DependencyScanProperty(
                    "grid",
                    Constants.PropertyEditors.Aliases.BlockGrid,
                    [new DependencyScanValue(null, gridJson)]),
            ]);

    private static string ModernGrid(params object[] properties)
    {
        var values = properties.Length == 0
            ? Array.Empty<object>()
            : properties;

        return JsonSerializer.Serialize(new
        {
            layout = new { },
            contentData = new[]
            {
                new
                {
                    contentTypeKey = BlockTypeKey,
                    key = Guid.NewGuid(),
                    values,
                },
            },
        });
    }

    private static object Property(string alias, string editorAlias, object? value) =>
        new
        {
            alias,
            editorAlias,
            culture = (string?)null,
            segment = (string?)null,
            value,
        };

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

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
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
