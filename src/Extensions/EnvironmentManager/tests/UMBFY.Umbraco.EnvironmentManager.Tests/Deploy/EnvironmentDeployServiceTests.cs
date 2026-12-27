using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Deploy;

/// <summary>
/// Real comparison, planning and approval; only the two sites, the stores and the applying itself are stand-ins.
/// </summary>
public sealed class EnvironmentDeployServiceTests
{
    private static readonly DeployActor Editor = new("editor", CanApprove: false);
    private static readonly DeployActor Lead = new("lead", CanApprove: true);

    [Fact]
    public async Task Preview_ListsOnlyWhatDiffers_AndChangesNothing()
    {
        var site = new Harness(EnvironmentType.Staging);

        DeployPreview preview = await site.PreviewAsync(Editor);

        Assert.Null(preview.RefusalReason);
        Assert.Equal(DeploymentRule.Confirm, preview.Rule);
        Assert.Equal("News", Assert.Single(preview.Differences).Name);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task Preview_StillCompares_WhenTheTargetDoesNotAcceptDeployments()
    {
        var site = new Harness(EnvironmentType.Staging) { TargetAccepts = false };

        DeployPreview preview = await site.PreviewAsync(Editor);

        Assert.Single(preview.Differences);
        Assert.Contains("only lets this site compare", preview.RefusalReason, StringComparison.Ordinal);
        Assert.Equal(DeployStatus.Refused, (await site.DeployAsync(preview, Editor, confirmed: true)).Status);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task ContentPreview_ShowsThePickedPages_AndNotTheRestOfTheSite()
    {
        var site = new Harness(EnvironmentType.Development);
        var root = new Page("Home", Text: "old");
        var news = new Page("News", root);
        site.SourcePages.AddRange([root with { Text = "new" }, news]);
        site.TargetPages.Add(root);

        DeployPreview preview = await site.PreviewAsync(Editor, new ContentScope { Documents = [news.Key] });

        // Neither the changed page above it nor the document type that has nothing to do with it.
        Assert.Equal("News", Assert.Single(preview.Differences).Name);
    }

    [Fact]
    public async Task ContentPreview_ShowsAMovedPageAsChanged_NotAsADelete()
    {
        var site = new Harness(EnvironmentType.Development);
        var root = new Page("Home");
        var archive = new Page("Archive");
        var news = new Page("News", root);
        site.SourcePages.AddRange([root, archive, news with { Parent = archive }]);
        site.TargetPages.AddRange([root, news]);

        DeployPreview preview = await site.PreviewAsync(Editor, new ContentScope { Documents = [root.Key], Descendants = true });

        Assert.Equal(
            [("Archive", DifferenceState.Added), ("News", DifferenceState.Modified)],
            preview.Differences.OrderBy(d => d.Name).Select(d => (d.Name, d.State)));
    }

    [Fact]
    public async Task ContentPreview_OffersADelete_WhenThePageIsGone()
    {
        var site = new Harness(EnvironmentType.Development);
        var root = new Page("Home");
        site.SourcePages.Add(root);
        site.TargetPages.AddRange([root, new Page("Old", root)]);

        DeployPreview preview = await site.PreviewAsync(Editor, new ContentScope { Documents = [root.Key], Descendants = true });

        Assert.Equal(DifferenceState.Removed, Assert.Single(preview.Differences).State);
    }

    [Fact]
    public async Task Content_IsNotDeployed_WhenThePageChangedAfterThePreview()
    {
        var site = new Harness(EnvironmentType.Development);
        var root = new Page("Home", Text: "reviewed");
        site.SourcePages.Add(root);
        var scope = new ContentScope { Documents = [root.Key] };
        DeployPreview preview = await site.PreviewAsync(Editor, scope);
        site.SourcePages[0] = root with { Text = "changed since" };

        DeployOutcome outcome = await site.DeployAsync(preview, Editor);

        Assert.Equal(DeployStatus.ReviewAgain, outcome.Status);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task Direct_DeploysAndVerifiesInOneCall()
    {
        var site = new Harness(EnvironmentType.Development);

        DeployOutcome outcome = await site.DeployAsync(await site.PreviewAsync(Editor), Editor);

        Assert.Equal(DeployStatus.Deployed, outcome.Status);
        Assert.Equal(VerificationStatus.Verified, outcome.Verification!.Status);
        Assert.Equal("editor", Assert.Single(outcome.Approval!.Decisions).Actor);
    }

    [Fact]
    public async Task Confirm_AsksOnce_ThenDeploys()
    {
        var site = new Harness(EnvironmentType.Staging);
        DeployPreview preview = await site.PreviewAsync(Editor);

        DeployOutcome asked = await site.DeployAsync(preview, Editor);
        Assert.Equal(DeployStatus.ConfirmationRequired, asked.Status);
        Assert.NotEmpty(asked.Reasons);
        Assert.Empty(site.Execution.Runs);

        Assert.Equal(DeployStatus.Deployed, (await site.DeployAsync(preview, Editor, confirmed: true)).Status);
    }

    [Fact]
    public async Task Production_WaitsForSomeoneElse_EvenWhenTheRequesterMayApprove()
    {
        var site = new Harness(EnvironmentType.Production);

        DeployOutcome outcome = await site.DeployAsync(await site.PreviewAsync(Lead), Lead, confirmed: true);

        Assert.Equal(DeployStatus.WaitingForApproval, outcome.Status);
        Assert.Empty(site.Execution.Runs);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            site.Approvals.ApproveAsync(outcome.Approval!.Id, Lead.Name));
        Assert.Equal(DeployStatus.Refused, (await site.Service.RunApprovedAsync(outcome.Approval!.Id, Lead)).Status);
    }

    [Fact]
    public async Task Production_DeploysOnceApproved_AndLeavesTheWaitingList()
    {
        var site = new Harness(EnvironmentType.Production);
        DeployOutcome waiting = await site.DeployAsync(await site.PreviewAsync(Editor), Editor);
        Assert.Equal(waiting.Approval!.Id, Assert.Single(await site.Service.ListPendingAsync()).Approval.Id);

        await site.Approvals.ApproveAsync(waiting.Approval.Id, Lead.Name);
        Assert.Single(await site.Service.ListPendingAsync());

        Assert.Equal(DeployStatus.Deployed, (await site.Service.RunApprovedAsync(waiting.Approval.Id, Editor)).Status);
        Assert.Empty(await site.Service.ListPendingAsync());
    }

    [Theory]
    [InlineData(true, DeployStatus.Deployed)]
    [InlineData(false, DeployStatus.WaitingForApproval)]
    public async Task SelfApproval_NeedsBothTheSettingAndThePermission(bool canApprove, DeployStatus expected)
    {
        var site = new Harness(EnvironmentType.Production);
        site.Options.Approval.RequesterCanApproveOwnPlan = true;
        var actor = new DeployActor("someone", canApprove);

        Assert.Equal(expected, (await site.DeployAsync(await site.PreviewAsync(actor), actor, confirmed: true)).Status);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangeOnEitherSiteAfterThePreview_AsksToReviewAgain(bool onTarget)
    {
        var site = new Harness(EnvironmentType.Development);
        DeployPreview preview = await site.PreviewAsync(Editor);
        (onTarget ? site.Target : site.Source).Add(Type("Someone else's", "other"));

        DeployOutcome outcome = await site.DeployAsync(preview, Editor);

        Assert.Equal(DeployStatus.ReviewAgain, outcome.Status);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task ApprovedDeployment_IsNotRun_WhenTheTargetChangedSince()
    {
        var site = new Harness(EnvironmentType.Production);
        DeployOutcome waiting = await site.DeployAsync(await site.PreviewAsync(Editor), Editor);
        await site.Approvals.ApproveAsync(waiting.Approval!.Id, Lead.Name);
        site.Target.Add(Type("Someone else's", "other"));

        Assert.Equal(
            DeployStatus.ReviewAgain,
            (await site.Service.RunApprovedAsync(waiting.Approval.Id, Editor)).Status);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task Delete_IsNeverDirect_AndNamesWhatGoes()
    {
        var site = new Harness(EnvironmentType.Development);
        site.Target.Add(Type("Old page", "oldPage"));
        DeployPreview preview = await site.PreviewAsync(Editor);
        string delete = preview.Differences.Single(d => d.State == DifferenceState.Removed).StableKey;

        DeployOutcome asked = await site.DeployAsync(preview, Editor, confirmed: false, delete);
        Assert.Equal(DeployStatus.ConfirmationRequired, asked.Status);
        Assert.Contains(asked.Reasons, r => r.Contains("Old page", StringComparison.Ordinal));
        Assert.Empty(site.Execution.Runs);

        Assert.Equal(DeployStatus.Deployed, (await site.DeployAsync(preview, Editor, confirmed: true, delete)).Status);
    }

    [Fact]
    public async Task NothingPicked_IsRefused()
    {
        var site = new Harness(EnvironmentType.Development);
        DeployPreview preview = await site.PreviewAsync(Editor);

        DeployOutcome outcome = await site.Service.DeployAsync(
            new DeployRequest(preview.Comparison!.Id, [], Confirmed: true),
            Editor);

        Assert.Equal(DeployStatus.Refused, outcome.Status);
        Assert.Empty(site.Execution.Runs);
    }

    [Fact]
    public async Task TighterRule_WithdrawsAnApprovalGivenUnderTheOldOne()
    {
        var site = new Harness(EnvironmentType.Development);
        site.Execution.Result = DeploymentStatus.Failed;
        DeployPreview preview = await site.PreviewAsync(Editor);
        DeployOutcome failed = await site.DeployAsync(preview, Editor);
        Assert.Equal(DeployStatus.Failed, failed.Status);
        Assert.Equal(ApprovalRequestStatus.Approved, failed.Approval!.Status);

        site.Options.DeploymentRules.Development = DeploymentRule.Approval;

        ApprovalRequest? now = await site.Approvals.RevalidateAndInvalidateIfNeededAsync(failed.Plan!.Id);
        Assert.Equal("DeployRuleTightened", now!.InvalidationReason);
        Assert.Equal(DeployStatus.WaitingForApproval, (await site.DeployAsync(preview, Editor)).Status);
    }

    [Fact]
    public async Task ClosedBrowser_DoesNotStopADeploymentThatStarted()
    {
        var site = new Harness(EnvironmentType.Development);
        DeployPreview preview = await site.PreviewAsync(Editor);
        using var browser = new CancellationTokenSource();
        site.Execution.OnRun = browser.Cancel;

        DeployOutcome outcome = await site.Service.DeployAsync(
            new DeployRequest(preview.Comparison!.Id, [preview.Differences[0].StableKey], Confirmed: false),
            Editor,
            browser.Token);

        Assert.Equal(DeployStatus.Deployed, outcome.Status);
        Assert.False(site.Execution.Token.CanBeCanceled);
    }

    [Fact]
    public async Task FailedVerification_StillReportsTheDeployment()
    {
        var site = new Harness(EnvironmentType.Development);
        site.Verification.Throws = true;

        DeployOutcome outcome = await site.DeployAsync(await site.PreviewAsync(Editor), Editor);

        Assert.Equal(DeployStatus.Deployed, outcome.Status);
        Assert.Null(outcome.Verification);
        Assert.Contains("could not be checked", outcome.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Production", DeploymentRule.Approval)]
    [InlineData("Development", DeploymentRule.Direct)]
    [InlineData("nonsense", DeploymentRule.Approval)]
    public async Task DeployingIntoThisSite_UsesTheTypeItWasGiven_NotLocal(string ownType, DeploymentRule expected)
    {
        var registry = new InMemoryEnvironmentRegistry();
        ManagedEnvironment self = await registry.RegisterAsync(
            new EnvironmentRegistrationRequest("Local", EnvironmentType.Local, null, true, null, AuthenticationType.None, null),
            EnvironmentConnectionState.Empty,
            "test");
        var resolver = new DeploymentRuleResolver(
            registry,
            EnvironmentManagerOptionsFor(new EnvironmentManagerOptions { LocalEnvironmentType = ownType }));

        Assert.Equal(expected, await resolver.ResolveAsync(self.Id));
        Assert.Equal(DeploymentRule.Approval, await resolver.ResolveAsync(Guid.NewGuid()));
    }

    private static Guid KeyOf(string alias) =>
        new(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(alias)).AsSpan(0, 16));

    private static SnapshotItem Type(string name, string alias)
    {
        Guid key = KeyOf(alias);
        return SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
            name,
            new
            {
                key,
                alias,
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            alias);
    }

    /// <summary>A document of a stand-in site.</summary>
    private sealed record Page(string Name, Page? Parent = null, string Text = "")
    {
        public Guid Key { get; init; } = Guid.NewGuid();

        public static IEnumerable<SnapshotItem> Read(List<Page> site, ContentScope scope)
        {
            Page[] picked = site
                .Where(p => scope.Documents.Contains(p.Key)
                    || scope.AlsoDocuments.Contains(p.Key)
                    || (scope.Descendants && p.Above().Any(a => scope.Documents.Contains(a.Key))))
                .ToArray();
            return picked.Select(p => p.ToItem(context: false))
                .Concat(picked.SelectMany(p => p.Above()).DistinctBy(p => p.Key).ExceptBy(picked.Select(p => p.Key), p => p.Key)
                    .Select(p => p.ToItem(context: true)));
        }

        private IEnumerable<Page> Above() => Parent is null ? [] : [Parent, .. Parent.Above()];

        private SnapshotItem ToItem(bool context) => SnapshotItemFactory.Create(
            SnapshotItemKind.Content,
            Key,
            Name,
            new ContentPayload
            {
                Key = Key,
                TypeKey = KeyOf("home"),
                TypeAlias = "home",
                ParentKey = Parent?.Key,
                Name = Name,
                Values = [new ContentPayloadValue("text", null, null, Text)],
            }.ToCanonical(),
            attributes: context ? new Dictionary<string, string> { [ContentAttributes.Context] = "true" } : null);
    }

    private sealed class Harness : ISnapshotCaptureService, IEnvironmentComparisonService, IEnvironmentPromotionPlanService,
        IApprovalRequestStore, IEnvironmentProbe
    {
        private readonly InMemoryEnvironmentRegistry _registry = new();
        private readonly Dictionary<Guid, EnvironmentSnapshot> _snapshots = [];
        private readonly Dictionary<Guid, EnvironmentComparison> _comparisons = [];
        private readonly Dictionary<Guid, PromotionPlan> _plans = [];
        private readonly Dictionary<Guid, ApprovalRequest> _approvals = [];
        private readonly Guid _sourceId;
        private readonly Guid _targetId;

        public Harness(EnvironmentType targetType)
        {
            _sourceId = Register("This site", EnvironmentType.Local, endpoint: null);
            _targetId = Register("Target", targetType, "https://target.example.com");

            var monitor = EnvironmentManagerOptionsFor(Options);
            var rules = new DeploymentRuleResolver(_registry, monitor);
            Approvals = new EnvironmentApprovalService(
                this,
                this,
                new ApprovalPolicyEvaluator(() => Options.Approval.ToPolicy()),
                rules: rules);
            Verification = new FakeVerification(_plans);
            Execution = new FakeExecution(_plans);
            Service = new EnvironmentDeployService(
                _registry,
                this,
                this,
                Store,
                new DependencyAnalysisEngine(),
                this,
                this,
                Approvals,
                this,
                Execution,
                Verification,
                new PromotionRouteService(new InMemoryPromotionRouteStore(), _registry),
                rules,
                monitor,
                NullLogger<EnvironmentDeployService>.Instance);
        }

        public EnvironmentManagerOptions Options { get; } = new();

        public List<SnapshotItem> Source { get; } = [Type("Home", "home"), Type("News", "news")];

        public List<SnapshotItem> Target { get; } = [Type("Home", "home")];

        public List<Page> SourcePages { get; } = [];

        public List<Page> TargetPages { get; } = [];

        public InMemorySnapshotStore Store { get; } = new(EnvironmentManagerOptionsFor(new EnvironmentManagerOptions { SnapshotRetentionCount = 0 }));

        public bool TargetAccepts { get; init; } = true;

        public EnvironmentApprovalService Approvals { get; }

        public FakeExecution Execution { get; }

        public FakeVerification Verification { get; }

        public EnvironmentDeployService Service { get; }

        public Task<DeployPreview> PreviewAsync(DeployActor actor, ContentScope? content = null) =>
            Service.PreviewAsync(_sourceId, _targetId, actor, content);

        public Task<DeployOutcome> DeployAsync(DeployPreview preview, DeployActor actor, bool confirmed = false, string? key = null) =>
            Service.DeployAsync(
                new DeployRequest(preview.Comparison!.Id, [key ?? preview.Differences.First(d => d.State == DifferenceState.Added).StableKey], confirmed),
                actor);

        private Guid Register(string name, EnvironmentType type, string? endpoint) =>
            _registry.RegisterAsync(
                    new EnvironmentRegistrationRequest(name, type, endpoint is null ? null : new Uri(endpoint), true, null, AuthenticationType.None, null),
                    EnvironmentConnectionState.Empty,
                    "test")
                .GetAwaiter()
                .GetResult()
                .Id;

        public async Task<ConnectionProbeResult> TestConnectionAsync(Guid environmentId, string? actor = null, CancellationToken cancellationToken = default)
        {
            string[] capabilities = TargetAccepts ? ["AcceptDeployments"] : ["Snapshot"];
            await _registry.UpdateConnectionStateAsync(
                environmentId,
                new EnvironmentConnectionState(
                    AuthenticationType.None,
                    null,
                    null,
                    null,
                    ConnectionStatus.Healthy,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    capabilities),
                actor,
                cancellationToken);
            return new ConnectionProbeResult(ConnectionStatus.Healthy, "ok", capabilities: capabilities);
        }

        public Task<EnvironmentSnapshot> CaptureAsync(Guid environmentId, string? actor = null, CancellationToken cancellationToken = default) =>
            CaptureAsync(environmentId, scope: null, actor, cancellationToken);

        public Task<EnvironmentSnapshot> CaptureAsync(Guid environmentId, ContentScope? scope, string? actor, CancellationToken cancellationToken)
        {
            bool isSource = environmentId == _sourceId;
            IEnumerable<SnapshotItem> content = scope is null ? [] : Page.Read(isSource ? SourcePages : TargetPages, scope);
            var snapshot = new EnvironmentSnapshot(
                Guid.NewGuid(),
                environmentId,
                DateTimeOffset.UtcNow,
                SnapshotSchemaVersion.CurrentLabel,
                [.. isSource ? Source : Target, .. content],
                scope: scope);
            _snapshots[snapshot.SnapshotId] = snapshot;
            Store.SaveAsync(snapshot, cancellationToken);
            return Task.FromResult(snapshot);
        }

        public Task<EnvironmentComparison> CompareAsync(ComparisonRequest request, string? actor = null, CancellationToken cancellationToken = default)
        {
            EnvironmentComparison comparison = new SnapshotComparisonEngine().Compare(
                _snapshots[request.SourceSnapshotId!.Value],
                _snapshots[request.TargetSnapshotId!.Value]);
            _comparisons[comparison.Id] = comparison;
            return Task.FromResult(comparison);
        }

        Task<EnvironmentComparison?> IEnvironmentComparisonService.GetAsync(Guid comparisonId, CancellationToken cancellationToken) =>
            Task.FromResult(_comparisons.GetValueOrDefault(comparisonId));

        public Task<PromotionPlan> CreateAsync(
            Guid comparisonId,
            PlanSelection selection,
            Guid? impactAnalysisId = null,
            string? createdBy = null,
            bool persist = true,
            CancellationToken cancellationToken = default)
        {
            EnvironmentComparison comparison = _comparisons[comparisonId];
            EnvironmentSnapshot target = _snapshots[comparison.TargetSnapshotId];
            var dependencies = new DependencyAnalysisEngine();
            DependencyAnalysis analysis = dependencies.AnalyzeComparison(_snapshots[comparison.SourceSnapshotId], target, comparison);
            PromotionPlan plan = new PromotionPlanEngine().CreatePlan(
                comparison,
                analysis,
                new ImpactAnalysisEngine().Analyze(comparison, analysis),
                selection,
                createdBy: createdBy,
                targetDependencyAnalysis: dependencies.AnalyzeSnapshot(target));

            // The real service hands back the stored plan when the same thing is planned twice.
            PromotionPlan stored = _plans.Values.FirstOrDefault(p => p.PlanFingerprint == plan.PlanFingerprint) ?? plan;
            _plans[stored.Id] = stored;
            return Task.FromResult(stored);
        }

        Task<PromotionPlan?> IEnvironmentPromotionPlanService.GetAsync(Guid planId, CancellationToken cancellationToken) =>
            Task.FromResult(_plans.GetValueOrDefault(planId));

        public Task<PlanFreshnessResult> ValidateFreshnessAsync(Guid planId, CancellationToken cancellationToken = default)
        {
            PromotionPlan plan = _plans[planId];
            return Task.FromResult(new PlanFreshnessResult(
                FreshnessState.Fresh,
                null,
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint,
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint));
        }

        public async Task<PreflightResult> RunPreflightAsync(Guid planId, CancellationToken cancellationToken = default) =>
            PlanPreflightEngine.Run(_plans[planId], await ValidateFreshnessAsync(planId, cancellationToken));

        public Task<ApprovalRequest> SaveAsync(ApprovalRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(_approvals[request.Id] = request);

        public Task<ApprovalRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_approvals.GetValueOrDefault(requestId));

        public Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_approvals.Values.Where(a => a.PlanId == planId).MaxBy(a => a.RequestedUtc));

        public Task<IReadOnlyList<ApprovalRequest>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApprovalRequest>>(_approvals.Values.Where(a => a.PlanId == planId).ToArray());

        public Task<IReadOnlyList<ApprovalRequest>> ListAsync(
            Guid? planId = null,
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            ApprovalRequestStatus? status = null,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApprovalRequest>>(_approvals.Values.Where(a => a.Status == status).ToArray());

        public Task<ApprovalRequest?> TryUpdateAsync(ApprovalRequest request, int expectedConcurrencyToken, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApprovalRequest?>(_approvals[request.Id] = request);

        public Task<EnvironmentSnapshot> BuildLocalInstallSnapshotAsync(ContentScope? scope = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        Task<EnvironmentSnapshot?> ISnapshotCaptureService.GetAsync(Guid environmentId, Guid snapshotId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetLatestAsync(Guid environmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(Guid environmentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        Task<IReadOnlyList<ComparisonListEntry>> IEnvironmentComparisonService.ListAsync(Guid? sourceEnvironmentId, Guid? targetEnvironmentId, int skip, int take, CancellationToken cancellationToken) => throw new NotSupportedException();

        Task<int> IEnvironmentComparisonService.CountAsync(Guid? sourceEnvironmentId, Guid? targetEnvironmentId, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<ComparisonDetailPage> GetDifferencesAsync(Guid comparisonId, DifferenceState? state = null, SnapshotItemKind? kind = null, string? search = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        Task<IReadOnlyList<PromotionPlan>> IEnvironmentPromotionPlanService.ListAsync(Guid? sourceEnvironmentId, Guid? targetEnvironmentId, Guid? comparisonId, PlanStatus? status, int skip, int take, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class FakeExecution(Dictionary<Guid, PromotionPlan> plans) : IEnvironmentPromotionExecutionService
    {
        public List<Deployment> Runs { get; } = [];

        public DeploymentStatus Result { get; set; } = DeploymentStatus.Succeeded;

        public Action? OnRun { get; set; }

        public CancellationToken Token { get; private set; }

        public Task<Deployment> ExecuteAsync(Guid planId, string actor, bool productionConfirmed = false, CancellationToken cancellationToken = default)
        {
            Token = cancellationToken;
            OnRun?.Invoke();
            PromotionPlan plan = plans[planId];
            var deployment = new Deployment(
                Guid.NewGuid(),
                planId,
                plan.PlanFingerprint,
                null,
                plan.SourceEnvironmentId,
                plan.TargetEnvironmentId,
                plan.SourceSnapshotId,
                plan.TargetSnapshotId,
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint,
                null,
                Result,
                actor,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                "1",
                "1",
                "fingerprint",
                [],
                []);
            Runs.Add(deployment);
            return Task.FromResult(deployment);
        }

        public Task<IReadOnlyList<Deployment>> ListAsync(Guid? sourceEnvironmentId = null, Guid? targetEnvironmentId = null, Guid? planId = null, DeploymentStatus? status = null, bool? activeOnly = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Deployment>>(Runs.Where(r => r.PlanId == planId).ToArray());

        public Task<Deployment?> GetAsync(Guid deploymentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<int> CountAsync(Guid? sourceEnvironmentId = null, Guid? targetEnvironmentId = null, Guid? planId = null, DeploymentStatus? status = null, bool? activeOnly = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<DeploymentStep>> GetStepsAsync(Guid deploymentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<DeploymentEvent>> GetEventsAsync(Guid deploymentId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Deployment> CancelAsync(Guid deploymentId, string actor, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }

    private sealed class FakeVerification(Dictionary<Guid, PromotionPlan> plans) : IEnvironmentDeploymentVerificationService
    {
        public bool Throws { get; set; }

        public Task<DeploymentVerification> VerifyAsync(Guid deploymentId, string actor, CancellationToken cancellationToken = default)
        {
            if (Throws)
            {
                throw new InvalidOperationException("target went away");
            }

            PromotionPlan plan = plans.Values.Last();
            return Task.FromResult(new DeploymentVerification(
                Guid.NewGuid(),
                deploymentId,
                "fingerprint",
                plan.Id,
                plan.PlanFingerprint,
                plan.SourceEnvironmentId,
                plan.TargetEnvironmentId,
                null,
                plan.TargetSnapshotId,
                plan.TargetSnapshotFingerprint,
                null,
                null,
                null,
                "1",
                "1",
                VerificationStatus.Verified,
                actor,
                DateTimeOffset.UtcNow,
                null,
                DateTimeOffset.UtcNow,
                [],
                [],
                [],
                new VerificationSummary(1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0),
                "fingerprint"));
        }

        public Task<DeploymentVerification?> GetAsync(Guid verificationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(Guid deploymentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<StepVerification>> GetStepsAsync(Guid verificationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<VerificationFinding>> GetFindingsAsync(Guid verificationId, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
