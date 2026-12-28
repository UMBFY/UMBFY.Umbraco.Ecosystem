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
/// CG-09.3: RTE edges feed Where Used / Safe Delete / Impact via the shared index.
/// </summary>
public sealed class RichTextDownstreamIntegrationTests
{
    private static readonly Guid Contact = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid About = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task ContactRteToAbout_SurfacesInWhereUsed_SafeDelete_AndImpact()
    {
        var index = new DependencyIndex(
            new DependencyEngine(
                [new RichTextScanner()],
                new TestElementPropertySchema(),
                NullLogger<DependencyEngine>.Instance),
            new InMemoryDependencyIndexStore(),
            new EmptyEnumerator(),
            IndexNullLogger.Instance);

        var rte = JsonSerializer.Serialize(new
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
                                        href = $"/{{localLink:{About}}}",
                                    },
                                },
                            },
                        },
                    },
                },
            },
        });

        await index.IndexSourceAsync(new DependencyScanRequest(
            Contact,
            [
                new DependencyScanProperty(
                    "body",
                    Constants.PropertyEditors.Aliases.RichText,
                    [new DependencyScanValue(null, rte)]),
            ]));

        var metadata = new FakeResolver(keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    WhereUsedSourceKind.Content,
                    key == Contact ? "Contact" : key == About ? "About" : "Item",
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string> { ["body"] = "Body" });
            }
            return map;
        });
        var auth = new AllowAllAuth();

        var whereUsed = await new WhereUsedService(index, metadata, auth)
            .GetWhereUsedAsync(About, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        var whereItem = Assert.Single(whereUsed.Items);
        Assert.Equal(Contact, whereItem.SourceKey);
        Assert.Equal(DependencyType.RichTextLink, whereItem.DependencyType);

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
        var safe = await new SafeDeleteService(
            new SafeDeleteImpactQuery(index, metadata, auth, SafeDeleteImpactNullLogger.Instance),
            new ContentGuardPolicyEvaluator(),
            TestEffectivePolicy.Licensed,
            new MemorySafeDeleteConfirmationStore(options),
            options,
            SafeDeleteServiceNullLogger.Instance)
            .EvaluateAsync(About, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.RequiresConfirmation, safe.Decision);
        Assert.Contains(safe.VisibleItems, i => i.SourceKey == Contact);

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
            && i.SourceKey == Contact
            && i.DependencyType == DependencyType.RichTextLink);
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
