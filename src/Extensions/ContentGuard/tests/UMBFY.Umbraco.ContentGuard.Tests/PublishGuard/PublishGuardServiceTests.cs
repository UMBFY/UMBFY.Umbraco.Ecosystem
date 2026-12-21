using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using ServiceNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.PublishGuard.PublishGuardService>;
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.PublishGuard;

public sealed class DependencyFindingEvaluatorTests
{
    private static readonly Guid Source = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Target = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private readonly DependencyFindingEvaluator _sut = new();

    [Fact]
    public void PublishedContentReference_ProducesNoFinding()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.ContentReference)],
            Meta(WhereUsedSourceState.Published),
            culturesInScope: null);
        Assert.Empty(findings);
    }

    [Fact]
    public void MissingContent_IsMissingTarget()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.ContentReference)],
            Meta(WhereUsedSourceState.Missing),
            null);
        var finding = Assert.Single(findings);
        Assert.Equal(ContentGuardFindingCode.MissingTarget, finding.Code);
    }

    [Fact]
    public void MissingMedia_IsUnavailableMedia()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.MediaReference, DependencyTargetKind.Media)],
            Meta(WhereUsedSourceState.Missing, WhereUsedSourceKind.Media),
            null);
        Assert.Equal(ContentGuardFindingCode.UnavailableMedia, Assert.Single(findings).Code);
    }

    [Fact]
    public void TrashedContent_IsTrashedTarget()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.ContentReference)],
            Meta(WhereUsedSourceState.Trashed),
            null);
        Assert.Equal(ContentGuardFindingCode.TrashedTarget, Assert.Single(findings).Code);
    }

    [Fact]
    public void TrashedMedia_IsUnavailableMedia()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.MediaReference, DependencyTargetKind.Media)],
            Meta(WhereUsedSourceState.Trashed, WhereUsedSourceKind.Media),
            null);
        Assert.Equal(ContentGuardFindingCode.UnavailableMedia, Assert.Single(findings).Code);
    }

    [Fact]
    public void UnpublishedContentReference_IsUnpublishedTarget()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.ContentReference)],
            Meta(WhereUsedSourceState.Draft),
            null);
        Assert.Equal(ContentGuardFindingCode.UnpublishedTarget, Assert.Single(findings).Code);
    }

    [Fact]
    public void UnpublishedRichTextLink_IsUnpublishedTarget()
    {
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [Edge(DependencyType.RichTextLink)],
            Meta(WhereUsedSourceState.Draft),
            null);
        Assert.Equal(ContentGuardFindingCode.UnpublishedTarget, Assert.Single(findings).Code);
    }

    [Fact]
    public void CultureScope_SkipsOutOfScopeEdges()
    {
        var edgeEn = Edge(DependencyType.ContentReference, culture: "en");
        var edgeDa = Edge(DependencyType.ContentReference, culture: "da");
        var findings = _sut.EvaluateOutboundEdges(
            Source,
            [edgeEn, edgeDa],
            Meta(WhereUsedSourceState.Missing),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "en" });
        Assert.Equal("en", Assert.Single(findings).Culture);
    }

    private static IndexedDependencyEdge Edge(
        DependencyType type,
        DependencyTargetKind kind = DependencyTargetKind.Content,
        string? culture = "en") =>
        new(
            Source,
            "cta",
            culture,
            null,
            Target,
            kind,
            type,
            "cta",
            "test",
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow);

    private static Dictionary<Guid, WhereUsedSourceMetadata> Meta(
        WhereUsedSourceState state,
        WhereUsedSourceKind kind = WhereUsedSourceKind.Content) =>
        new()
        {
            [Target] = new WhereUsedSourceMetadata(
                Target, kind, "Target", "page", state, new Dictionary<string, string>()),
        };
}

public sealed class PublishGuardServiceTests
{
    private static readonly Guid Source = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ValidTarget = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid MissingTarget = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RestrictedTarget = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid MediaTarget = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid OtherSource = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task SafePublish_WithValidDependencies_IsSafe()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [
            Edge(Source, ValidTarget),
            Edge(Source, MediaTarget, kind: DependencyTargetKind.Media, type: DependencyType.MediaReference),
        ]);
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task ZeroDependencies_IsSafe()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastRebuildUtc,
            DateTimeOffset.UtcNow.ToString("O"));
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Theory]
    [InlineData(SafeDeletePolicyMode.Warn, ContentGuardDecisionKind.Warning)]
    [InlineData(SafeDeletePolicyMode.RequireConfirmation, ContentGuardDecisionKind.RequiresConfirmation)]
    [InlineData(SafeDeletePolicyMode.Block, ContentGuardDecisionKind.Blocked)]
    public async Task MissingContent_FollowsPolicy(SafeDeletePolicyMode policy, ContentGuardDecisionKind expected)
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: policy, metadata: MissingMetadata);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(expected, result.Decision);
        Assert.Contains(result.VisibleFindings, f => f.Code == ContentGuardFindingCode.MissingTarget);
    }

    [Fact]
    public async Task MissingMedia_IsDetected()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            Source,
            [Edge(Source, MissingTarget, kind: DependencyTargetKind.Media, type: DependencyType.MediaReference)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block, metadata: MissingMetadata);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.Contains(result.VisibleFindings, f => f.Code == ContentGuardFindingCode.UnavailableMedia);
    }

    [Fact]
    public async Task TrashedTarget_IsDetected()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, ValidTarget)]);
        var sut = CreateService(
            store,
            policy: SafeDeletePolicyMode.Block,
            metadata: _ => new Dictionary<Guid, WhereUsedSourceMetadata>
            {
                [ValidTarget] = new(
                    ValidTarget, WhereUsedSourceKind.Content, "Trash", "page",
                    WhereUsedSourceState.Trashed, new Dictionary<string, string>()),
            });
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.Contains(result.VisibleFindings, f => f.Code == ContentGuardFindingCode.TrashedTarget);
    }

    [Fact]
    public async Task UnpublishedTarget_IsDetected_PublishedPasses()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, ValidTarget)]);
        var draft = CreateService(
            store,
            policy: SafeDeletePolicyMode.Block,
            metadata: _ => new Dictionary<Guid, WhereUsedSourceMetadata>
            {
                [ValidTarget] = new(
                    ValidTarget, WhereUsedSourceKind.Content, "Draft", "page",
                    WhereUsedSourceState.Draft, new Dictionary<string, string>()),
            });
        Assert.Equal(
            ContentGuardDecisionKind.Blocked,
            (await draft.EvaluateAsync(Source, null, FakeUser.Instance)).Decision);

        var published = CreateService(store, policy: SafeDeletePolicyMode.Block);
        Assert.Equal(
            ContentGuardDecisionKind.Safe,
            (await published.EvaluateAsync(Source, null, FakeUser.Instance)).Decision);
    }

    [Fact]
    public async Task Warn_AllowsPublishWithoutConfirmation()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Warn, metadata: MissingMetadata);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task Block_DeniesPublish()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block, metadata: MissingMetadata);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task RequireConfirmation_SingleUse_AndCrossIsolation()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var options = CreateOptions(SafeDeletePolicyMode.RequireConfirmation);
        var confirmation = new MemorySafeDeleteConfirmationStore(options);
        var sut = CreateService(store, options, confirmation, metadata: MissingMetadata);

        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
        var evaluation = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, evaluation.Fingerprint, evaluation.Context, FakeUser.Instance, null));
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));

        // Safe Delete ticket must not authorize publish
        confirmation.Register(FakeUser.Instance.Key, Source, evaluation.Fingerprint, operation: ContentGuardOperation.SafeDelete);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));

        // Other problematic target cannot consume this source's confirmation
        await store.ReplaceSourceEdgesAsync(OtherSource, [Edge(OtherSource, MissingTarget)]);
        Assert.True(await sut.TryConfirmAsync(Source, evaluation.Fingerprint, evaluation.Context, FakeUser.Instance, null));
        Assert.False(await sut.CanProceedWithPublishAsync(OtherSource, null, FakeUser.Instance));
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task CultureBoundConfirmation_DoesNotAuthorizeOtherCulture()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [
            Edge(Source, MissingTarget, culture: "en"),
            Edge(Source, MissingTarget, culture: "da", property: "ctaDa"),
        ]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.RequireConfirmation, metadata: MissingMetadata);
        var en = await sut.EvaluateAsync(Source, ["en"], FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, en.Fingerprint, en.Context, FakeUser.Instance, ["en"]));
        Assert.False(await sut.CanProceedWithPublishAsync(Source, ["da"], FakeUser.Instance));
        Assert.True(await sut.CanProceedWithPublishAsync(Source, ["en"], FakeUser.Instance));
    }

    [Fact]
    public async Task Fingerprint_InvalidatesWhenTargetStateChanges()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, ValidTarget)]);
        var states = new Dictionary<Guid, WhereUsedSourceState> { [ValidTarget] = WhereUsedSourceState.Draft };
        var sut = CreateService(
            store,
            policy: SafeDeletePolicyMode.RequireConfirmation,
            metadata: keys => keys.ToDictionary(
                k => k,
                k => new WhereUsedSourceMetadata(
                    k, WhereUsedSourceKind.Content, "X", "page",
                    states[k], new Dictionary<string, string>())));

        var first = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, first.Fingerprint, first.Context, FakeUser.Instance, null));

        states[ValidTarget] = WhereUsedSourceState.Trashed;
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
        var second = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.NotEqual(first.Fingerprint, second.Fingerprint);
    }

    [Fact]
    public async Task Fingerprint_InvalidatesWhenDependencyAddedOrRemoved()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget, "a")]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.RequireConfirmation, metadata: MissingMetadata);
        var first = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, first.Fingerprint, first.Context, FakeUser.Instance, null));

        await store.ReplaceSourceEdgesAsync(Source, [
            Edge(Source, MissingTarget, "a"),
            Edge(Source, MissingTarget, "b"),
        ]);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));

        await store.ReplaceSourceEdgesAsync(Source, []);
        var cleared = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, cleared.Decision);
        Assert.NotEqual(first.Fingerprint, cleared.Fingerprint);
    }

    [Fact]
    public async Task UnauthorizedFinding_IsNotDisclosed_ButStillEnforced()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, RestrictedTarget)]);
        var sut = CreateService(
            store,
            policy: SafeDeletePolicyMode.Block,
            auth: new FakeAuth([ValidTarget]),
            metadata: keys => keys.ToDictionary(
                k => k,
                k => new WhereUsedSourceMetadata(
                    k, WhereUsedSourceKind.Content, "Secret", "page",
                    WhereUsedSourceState.Trashed, new Dictionary<string, string>())));

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.Empty(result.VisibleFindings);
        Assert.True(result.HasRestrictedFindings);
        Assert.Equal(1, result.TotalFindingCount);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task Bulk_MixedSafeAndBlocked_ReportsBoth()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block, metadata: MissingMetadata);
        var bulk = await sut.EvaluateManyAsync(
            [(OtherSource, null), (Source, null)],
            FakeUser.Instance);
        Assert.Contains(bulk.Targets, t => t.SourceKey == OtherSource && t.Decision == ContentGuardDecisionKind.Safe);
        Assert.Contains(bulk.Targets, t => t.SourceKey == Source && t.Decision == ContentGuardDecisionKind.Blocked);
        Assert.True(bulk.AnyMustBlock);
    }

    [Fact]
    public async Task UnhealthyIndex_IsIndeterminate()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task LookupException_IsIndeterminate_NotSafe()
    {
        var sut = CreateService(new ThrowingIndex());
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task PublishGuardDisabled_AllowsPublish_IndependentlyOfSafeDelete()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block, publishEnabled: false, metadata: MissingMetadata);
        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.Equal(ContentGuardReasonCode.FeatureDisabled, result.Reason);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task ExpiredConfirmation_Fails()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var options = CreateOptions(SafeDeletePolicyMode.RequireConfirmation);
        var confirmation = new MemorySafeDeleteConfirmationStore(options);
        var sut = CreateService(store, options, confirmation, metadata: MissingMetadata);
        var evaluation = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        confirmation.Register(
            FakeUser.Instance.Key,
            Source,
            evaluation.Fingerprint,
            ttl: TimeSpan.FromMilliseconds(1),
            operation: ContentGuardOperation.Publish,
            context: evaluation.Context);
        await Task.Delay(20);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task OtherUser_CannotReuseConfirmation()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, MissingTarget)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.RequireConfirmation, metadata: MissingMetadata);
        var evaluation = await sut.EvaluateAsync(Source, null, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, evaluation.Fingerprint, evaluation.Context, FakeUser.Instance, null));
        var other = new FakeUser { Key = Guid.Parse("88888888-8888-8888-8888-888888888888") };
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, other));
    }

    // A fresh install schedules the index bootstrap in the background after the host reaches RuntimeLevel.Run, so a
    // publish can arrive while the index has never been built. Refusing it leaves an editor with a cancelled publish
    // and nothing to do about it, so the guard initialises the index first and then decides on real data.
    [Fact]
    public async Task NeverBuiltIndex_IsInitializedBeforeTheGuardDecides()
    {
        var store = new InMemoryDependencyIndexStore();
        var bootstrap = new FakeIndexBootstrap(store, markReady: true);
        var sut = CreateService(store, CreateOptions(SafeDeletePolicyMode.Block), bootstrap: bootstrap);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(1, bootstrap.Runs);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task NeverBuiltIndex_WithoutABootstrap_StaysIndeterminate()
    {
        var store = new InMemoryDependencyIndexStore();
        var sut = CreateService(store, CreateOptions(SafeDeletePolicyMode.Block), bootstrap: null);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.Equal(ContentGuardReasonCode.IndexUnhealthy, result.Reason);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task NeverBuiltIndex_WithTheWaitDisabled_DecidesImmediately()
    {
        var store = new InMemoryDependencyIndexStore();
        var bootstrap = new FakeIndexBootstrap(store, markReady: true);
        var options = CreateOptions(SafeDeletePolicyMode.Block, indexInitializationWaitSeconds: 0);
        var sut = CreateService(store, options, bootstrap: bootstrap);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(0, bootstrap.Runs);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
    }

    // A recorded index error is a real answer, not an ordering problem: it must not be papered over by a rebuild.
    [Fact]
    public async Task IndexWithARecordedError_IsNotRebuiltByTheGuard()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");
        var bootstrap = new FakeIndexBootstrap(store, markReady: true);
        var sut = CreateService(store, CreateOptions(SafeDeletePolicyMode.Block), bootstrap: bootstrap);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(0, bootstrap.Runs);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task BootstrapThatLeavesTheIndexUnhealthy_StillRefusesThePublish()
    {
        var store = new InMemoryDependencyIndexStore();
        var bootstrap = new FakeIndexBootstrap(store, markReady: false);
        var sut = CreateService(store, CreateOptions(SafeDeletePolicyMode.Block), bootstrap: bootstrap);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(1, bootstrap.Runs);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    [Fact]
    public async Task BootstrapThatThrows_RefusesThePublishRatherThanSurfacingTheError()
    {
        var store = new InMemoryDependencyIndexStore();
        var bootstrap = new ThrowingIndexBootstrap();
        var sut = CreateService(store, CreateOptions(SafeDeletePolicyMode.Block), bootstrap: bootstrap);

        var result = await sut.EvaluateAsync(Source, null, FakeUser.Instance);

        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, null, FakeUser.Instance));
    }

    private sealed class FakeIndexBootstrap : IContentGuardIndexBootstrap
    {
        private readonly InMemoryDependencyIndexStore _store;
        private readonly bool _markReady;

        public FakeIndexBootstrap(InMemoryDependencyIndexStore store, bool markReady)
        {
            _store = store;
            _markReady = markReady;
        }

        public int Runs { get; private set; }

        public async Task RunAsync(CancellationToken cancellationToken = default)
        {
            Runs++;
            if (_markReady)
            {
                await _store.SetMetaAsync(
                    ContentGuardIndexConstants.MetaLastRebuildUtc,
                    DateTimeOffset.UtcNow.ToString("O"),
                    cancellationToken);
            }
        }
    }

    private sealed class ThrowingIndexBootstrap : IContentGuardIndexBootstrap
    {
        public Task RunAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("bootstrap failed");
    }

    private static PublishGuardService CreateService(
        IDependencyIndexStore store,
        SafeDeletePolicyMode policy = SafeDeletePolicyMode.RequireConfirmation,
        bool publishEnabled = true,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var options = CreateOptions(policy, publishEnabled);
        return CreateService(store, options, new MemorySafeDeleteConfirmationStore(options), auth, metadata);
    }

    private static PublishGuardService CreateService(
        IDependencyIndex index,
        SafeDeletePolicyMode policy = SafeDeletePolicyMode.RequireConfirmation,
        bool publishEnabled = true,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var options = CreateOptions(policy, publishEnabled);
        return CreateService(index, options, new MemorySafeDeleteConfirmationStore(options), auth, metadata);
    }

    private static PublishGuardService CreateService(
        IDependencyIndexStore store,
        IOptionsMonitor<ContentGuardOptions> options,
        ISafeDeleteConfirmationStore confirmation,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        IContentGuardIndexBootstrap? bootstrap = null)
    {
        var index = new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        return CreateService(index, options, confirmation, auth, metadata, bootstrap);
    }

    private static PublishGuardService CreateService(
        IDependencyIndex index,
        IOptionsMonitor<ContentGuardOptions> options,
        ISafeDeleteConfirmationStore confirmation,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        IContentGuardIndexBootstrap? bootstrap = null)
    {
        var resolver = new DependencyTargetStateResolver(new FakeResolver(metadata ?? DefaultMetadata));
        return new PublishGuardService(
            index,
            resolver,
            new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
            EmptyDependencyLanguageFallbackMap.Instance,
            auth ?? new FakeAuth(null),
            new ContentGuardPolicyEvaluator(),
            confirmation,
            options,
            TestEffectivePolicy.Licensed,
            ServiceNullLogger.Instance,
            bootstrap);
    }

    private static PublishGuardService CreateService(
        IDependencyIndexStore store,
        IOptionsMonitor<ContentGuardOptions> options,
        IContentGuardIndexBootstrap? bootstrap) =>
        CreateService(store, options, new MemorySafeDeleteConfirmationStore(options), bootstrap: bootstrap);

    private static TestOptionsMonitor CreateOptions(
        SafeDeletePolicyMode policy,
        bool publishEnabled = true,
        int indexInitializationWaitSeconds = 60) =>
        new(new ContentGuardOptions
        {
            Enabled = true,
            SafeDelete = new SafeDeleteOptions
            {
                Enabled = true,
                Policy = SafeDeletePolicyMode.Block,
                ConfirmationTtlSeconds = 300,
                VisibleTake = 25,
            },
            PublishGuard = new PublishGuardOptions
            {
                Enabled = publishEnabled,
                Policy = policy,
                ConfirmationTtlSeconds = 300,
                VisibleTake = 25,
                IndexInitializationWaitSeconds = indexInitializationWaitSeconds,
            },
            MultilingualValidation = new MultilingualValidationOptions
            {
                Enabled = true,
                RespectLanguageFallback = true,
            },
        });

    private static Dictionary<Guid, WhereUsedSourceMetadata> DefaultMetadata(IReadOnlyCollection<Guid> keys)
    {
        var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
        foreach (var key in keys)
        {
            var kind = key == MediaTarget ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content;
            map[key] = new WhereUsedSourceMetadata(
                key, kind, "Ok", "page", WhereUsedSourceState.Published, new Dictionary<string, string>());
        }

        return map;
    }

    private static Dictionary<Guid, WhereUsedSourceMetadata> MissingMetadata(IReadOnlyCollection<Guid> keys) =>
        keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                WhereUsedSourceKind.Content,
                string.Empty,
                string.Empty,
                WhereUsedSourceState.Missing,
                new Dictionary<string, string>()));

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string property = "cta",
        string? culture = "en",
        DependencyTargetKind kind = DependencyTargetKind.Content,
        DependencyType type = DependencyType.ContentReference) =>
        new(
            source,
            property,
            culture,
            null,
            target,
            kind,
            type,
            property,
            "test",
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow);

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }

    private sealed class FakeAuth(IEnumerable<Guid>? allowed) : IWhereUsedAuthorizationService
    {
        private readonly HashSet<Guid>? _allowed = allowed?.ToHashSet();

        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowed is null || _allowed.Contains(sourceKey));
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

    private sealed class NoOpEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            new(content.Key, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);

        public DependencyResult Analyze(DependencyScanRequest request) =>
            new(request.ContentKey, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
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

    private sealed class ThrowingIndex : IDependencyIndex
    {
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");
    }
}

