using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dashboard;

public sealed class DashboardAggregationTests
{
    [Fact]
    public async Task GetSummary_EmptyStores_ReturnsZeroCounts()
    {
        EnvironmentDashboardService service = CreateService();
        DashboardSummary summary = await service.GetSummaryAsync();

        Assert.Equal(0, summary.Environments.Total);
        Assert.Equal(0, summary.Environments.Connected);
        Assert.Equal(0, summary.Environments.Healthy);
        Assert.Empty(summary.Environments.Items);
        Assert.Equal(0, summary.Deployments.Active);
        Assert.Equal(0, summary.Deployments.Succeeded);
        Assert.Equal(0, summary.Approvals.Pending);
        Assert.Equal(0, summary.Drift.EnvironmentsWithActiveFindings);
        Assert.True(summary.SetupIncomplete);
    }

    [Fact]
    public async Task GetSummary_SeededEnvironment_AggregatesWithoutFabrication()
    {
        var registry = new InMemoryEnvironmentRegistry();
        var setup = new InMemorySetupStateStore();
        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest(
                "Staging",
                EnvironmentType.Staging,
                new Uri("https://staging.example"),
                isEnabled: true,
                Guid.Parse("11111111-1111-4111-8111-111111111101"),
                AuthenticationType.ApiKey,
                "staging-id"),
            new EnvironmentConnectionState(
                AuthenticationType.ApiKey,
                "envcred:11111111111141118111111111111101",
                "staging-id",
                "staging-id",
                ConnectionStatus.Healthy,
                DateTimeOffset.UtcNow,
                DateTimeOffset.UtcNow,
                "18.0.0",
                "0.12.0",
                1,
                HealthState.Healthy,
                "ok",
                EnvironmentCapabilityCatalog.LocalCapabilityNames),
            actor: "test");

        await setup.SaveAsync(
            new SetupState([SetupStep.CurrentEnvironmentIdentified], DateTimeOffset.UtcNow),
            CancellationToken.None);

        EnvironmentDashboardService service = CreateService(registry, setup: setup);
        DashboardSummary summary = await service.GetSummaryAsync();

        Assert.Equal(1, summary.Environments.Total);
        Assert.Equal(1, summary.Environments.Connected);
        Assert.Equal(1, summary.Environments.Healthy);
        Assert.Single(summary.Environments.Items);
        Assert.Equal("Staging", summary.Environments.Items[0].Name);
        Assert.Equal(0, summary.Deployments.Succeeded);
        Assert.True(summary.SetupIncomplete);
        Assert.False(summary.Environments.Items[0].IsLocalInstance);
        Assert.Equal(0, summary.Deployments.VerifiedLast7Days);
    }

    [Fact]
    public async Task GetSummary_LocalWithoutRemoteAuth_DisplaysHealthyNotUnauthorized()
    {
        var registry = new InMemoryEnvironmentRegistry();
        await registry.RegisterAsync(
            new EnvironmentRegistrationRequest(
                "Local (This instance)",
                EnvironmentType.Local,
                endpoint: null,
                isEnabled: true,
                Guid.Parse("22222222-2222-4222-8222-222222222201"),
                AuthenticationType.None,
                "ENV-A"),
            new EnvironmentConnectionState(
                AuthenticationType.None,
                credentialReference: null,
                expectedRemoteIdentity: "ENV-A",
                verifiedRemoteIdentity: null,
                ConnectionStatus.Unauthorized,
                lastCheckedUtc: null,
                lastSuccessfulConnectionUtc: null,
                detectedUmbracoVersion: "18.2.1",
                detectedPackageVersion: "1.0.0-rc.1",
                detectedProtocolVersion: 1,
                HealthState.Unknown,
                "local identity — no remote probe",
                EnvironmentCapabilityCatalog.LocalCapabilityNames),
            actor: "test");

        EnvironmentDashboardService service = CreateService(registry);
        DashboardSummary summary = await service.GetSummaryAsync();

        Assert.Equal(1, summary.Environments.Healthy);
        Assert.Equal(ConnectionStatus.Healthy.ToString(), summary.Environments.Items[0].ConnectionStatus);
        Assert.True(summary.Environments.Items[0].IsLocalInstance);
        Assert.Equal("18.2.1", summary.Environments.Items[0].DetectedUmbracoVersion);
        Assert.False(summary.Environments.Items[0].DriftBaselineConfigured);
        Assert.Null(summary.Environments.Items[0].SnapshotStatus);
    }

    private static EnvironmentDashboardService CreateService(
        IEnvironmentRegistry? registry = null,
        ISetupStateStore? setup = null) =>
        new(
            registry ?? new InMemoryEnvironmentRegistry(),
            new EmptyDeploymentStore(),
            new EmptyApprovalStore(),
            new EmptyVerificationStore(),
            new EmptyDriftStore(),
            new InMemorySnapshotStore(),
            setup ?? new InMemorySetupStateStore(),
            new EmptyRecoveryAssessmentStore());

    private sealed class EmptyDeploymentStore : IDeploymentStore
    {
        public Task<Deployment> SaveAsync(Deployment deployment, CancellationToken cancellationToken = default) =>
            Task.FromResult(deployment);

        public Task<Deployment?> TryUpdateAsync(Deployment deployment, int expectedConcurrencyToken, CancellationToken cancellationToken = default) =>
            Task.FromResult<Deployment?>(deployment);

        public Task<Deployment?> GetByIdAsync(Guid deploymentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Deployment?>(null);

        public Task<Deployment?> GetActiveForTargetAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Deployment?>(null);

        public Task<Deployment?> GetSuccessfulForPlanAsync(Guid planId, string planFingerprint, Guid targetEnvironmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Deployment?>(null);

        public Task<IReadOnlyList<Deployment>> ListAsync(
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            Guid? planId = null,
            DeploymentStatus? status = null,
            bool? activeOnly = null,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Deployment>>([]);

        public Task<int> CountAsync(
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            Guid? planId = null,
            DeploymentStatus? status = null,
            bool? activeOnly = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<DeploymentLock?> TryAcquireLockAsync(DeploymentLock deploymentLock, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeploymentLock?>(deploymentLock);

        public Task<bool> TryRenewLockAsync(
            Guid targetEnvironmentId,
            Guid deploymentId,
            long fencingToken,
            DateTimeOffset leaseExpiresUtc,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> ValidateFenceAsync(
            Guid targetEnvironmentId,
            Guid deploymentId,
            long fencingToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task ReleaseLockAsync(
            Guid targetEnvironmentId,
            Guid deploymentId,
            long? fencingToken = null,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<DeploymentLock?> GetLockAsync(Guid targetEnvironmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeploymentLock?>(null);

        public Task MarkStaleLockRecoveryAsync(Guid targetEnvironmentId, Guid deploymentId, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<RemoteExecutionReceipt?> GetReceiptAsync(Guid deploymentId, string stepFingerprint, CancellationToken cancellationToken = default) =>
            Task.FromResult<RemoteExecutionReceipt?>(null);

        public Task SaveReceiptAsync(RemoteExecutionReceipt receipt, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class EmptyApprovalStore : IApprovalRequestStore
    {
        public Task<ApprovalRequest> SaveAsync(ApprovalRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(request);

        public Task<ApprovalRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApprovalRequest?>(null);

        public Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApprovalRequest?>(null);

        public Task<IReadOnlyList<ApprovalRequest>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApprovalRequest>>([]);

        public Task<IReadOnlyList<ApprovalRequest>> ListAsync(
            Guid? planId = null,
            Guid? sourceEnvironmentId = null,
            Guid? targetEnvironmentId = null,
            ApprovalRequestStatus? status = null,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ApprovalRequest>>([]);

        public Task<ApprovalRequest?> TryUpdateAsync(ApprovalRequest request, int expectedConcurrencyToken, CancellationToken cancellationToken = default) =>
            Task.FromResult<ApprovalRequest?>(request);
    }

    private sealed class EmptyVerificationStore : IVerificationStore
    {
        public Task<DeploymentVerification> SaveAsync(DeploymentVerification verification, CancellationToken cancellationToken = default) =>
            Task.FromResult(verification);

        public Task<DeploymentVerification?> GetByIdAsync(Guid verificationId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DeploymentVerification?>(null);

        public Task<IReadOnlyList<DeploymentVerification>> ListForDeploymentAsync(Guid deploymentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeploymentVerification>>([]);

        public Task<IReadOnlyList<DeploymentVerification>> ListAsync(
            Guid? deploymentId = null,
            Guid? planId = null,
            Guid? targetEnvironmentId = null,
            VerificationStatus? status = null,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DeploymentVerification>>([]);
    }

    private sealed class EmptyDriftStore : IDriftStore
    {
        public Task<EnvironmentBaseline?> GetBaselineAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<EnvironmentBaseline?>(null);

        public Task SaveBaselineAsync(EnvironmentBaseline baseline, BaselineHistoryEntry historyEntry, BaselineHistoryEntry? supersededPrevious, DriftEvent baselineEvent, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<BaselineHistoryEntry>> ListBaselineHistoryAsync(Guid environmentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<BaselineHistoryEntry>>([]);

        public Task<DriftCheck> SaveCheckAsync(DriftCheck check, IReadOnlyList<DriftFinding> upsertFindings, IReadOnlyList<DriftFinding> resolveFindings, IReadOnlyList<DriftEvent> events, CancellationToken cancellationToken = default) =>
            Task.FromResult(check);

        public Task<DriftCheck?> GetCheckAsync(Guid checkId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DriftCheck?>(null);

        public Task<DriftCheck?> GetLatestCheckAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DriftCheck?>(null);

        public Task<IReadOnlyList<DriftCheck>> ListChecksAsync(Guid environmentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DriftCheck>>([]);

        public Task<DriftFinding?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DriftFinding?>(null);

        public Task<IReadOnlyList<DriftFinding>> ListFindingsAsync(Guid environmentId, DriftFindingStatus? status = null, DriftSeverity? severity = null, string? kind = null, string? differenceState = null, string? search = null, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DriftFinding>>([]);

        public Task<int> CountFindingsAsync(Guid environmentId, DriftFindingStatus? status = null, DriftSeverity? severity = null, string? kind = null, string? differenceState = null, string? search = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(0);

        public Task<IReadOnlyList<DriftFinding>> ListOpenFindingsAsync(Guid environmentId, Guid baselineLineageId, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DriftFinding>>([]);

        public Task<DriftFinding?> FindLatestBySignatureAsync(Guid environmentId, string signature, CancellationToken cancellationToken = default) =>
            Task.FromResult<DriftFinding?>(null);

        public Task<DriftFinding> AcknowledgeFindingAsync(DriftFinding finding, DriftEvent acknowledgeEvent, CancellationToken cancellationToken = default) =>
            Task.FromResult(finding);

        public Task<IReadOnlyList<DriftEvent>> ListEventsAsync(Guid environmentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<DriftEvent>>([]);

        public Task ResolveFindingsForBaselineChangeAsync(Guid environmentId, IReadOnlyList<DriftFinding> findings, IReadOnlyList<DriftEvent> events, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> IsSnapshotReferencedAsync(Guid snapshotId, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);
    }

    private sealed class EmptyRecoveryAssessmentStore : IRecoveryAssessmentStore
    {
        public Task<RecoveryAssessment> SaveAsync(RecoveryAssessment assessment, CancellationToken cancellationToken = default) =>
            Task.FromResult(assessment);

        public Task<RecoveryAssessment?> GetByIdAsync(Guid assessmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<RecoveryAssessment?>(null);

        public Task<IReadOnlyList<RecoveryAssessment>> ListForDeploymentAsync(Guid deploymentId, int skip = 0, int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<RecoveryAssessment>>([]);
    }
}
