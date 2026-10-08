using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Disposable validation-host orchestration for ENV-02.1 live proofs.
/// Uses real Umbraco services. Never mutates remote Environment Manager peers.
/// </summary>
public interface IEnvironmentManagerLiveValidationService
{
    Task<LiveValidationRuntimeStatus> GetRuntimeStatusAsync(CancellationToken cancellationToken = default);

    Task<LiveValidationSeedResult> SeedControlledSchemaAsync(CancellationToken cancellationToken = default);

    Task<LiveValidationMutationResult> ApplyControlledSemanticChangeAsync(CancellationToken cancellationToken = default);

    Task<EnvironmentSnapshot> CapturePersistedSnapshotAsync(CancellationToken cancellationToken = default);

    Task<LiveDeterminismProofResult> RunLocalDeterminismProofAsync(CancellationToken cancellationToken = default);

    Task<LiveRemoteProofResult> RunRemoteSnapshotProofAsync(
        Uri remoteEndpoint,
        string remoteApiKey,
        string expectedRemoteIdentity,
        CancellationToken cancellationToken = default);

    Task<LiveNegativeProofResult> RunNegativeIdentityProofAsync(
        Uri remoteEndpoint,
        string remoteApiKey,
        string wrongExpectedIdentity,
        CancellationToken cancellationToken = default);

    Task<LiveNegativeProofResult> RunIntegrityTamperProofAsync(CancellationToken cancellationToken = default);

    /// <summary>Seed asymmetric comparison fixture extras (source=Product, target=LegacyPage).</summary>
    Task<LiveValidationSeedResult> SeedComparisonExtrasAsync(string role, CancellationToken cancellationToken = default);

    /// <summary>ENV-03 historical comparison of two persisted snapshots (e.g. A vs C).</summary>
    Task<LiveComparisonProofResult> RunHistoricalComparisonProofAsync(
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        CancellationToken cancellationToken = default);

    /// <summary>ENV-03 dual-host live comparison (local Source vs remote Target).</summary>
    Task<LiveComparisonProofResult> RunLiveComparisonProofAsync(
        Uri remoteEndpoint,
        string remoteApiKey,
        string expectedRemoteIdentity,
        CancellationToken cancellationToken = default);

    /// <summary>ENV-04 drift lifecycle proof against local validation fixture.</summary>
    Task<LiveDriftProofResult> RunDriftProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-05 dependency graph / missing / reverse / transitive / determinism proof.</summary>
    Task<LiveDependencyProofResult> RunDependencyProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-06 impact analysis / risk / blast radius / planning readiness proof.</summary>
    Task<LiveImpactProofResult> RunImpactProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-07 promotion planning / ordering / closure / freshness / preflight proof.</summary>
    Task<LivePlanningProofResult> RunPlanningProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-08 approval governance / fingerprint binding / stale invalidation proof.</summary>
    Task<LiveApprovalProofResult> RunApprovalProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-09 controlled promotion execution / locking / idempotency / replay proof.</summary>
    Task<LiveExecutionProofResult> RunExecutionProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-10 post-promotion verification proof. Read-only; never mutates via verification.</summary>
    Task<LiveVerificationProofResult> RunVerificationProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-11 recovery assessment / plan / approve / execute / verify proof.</summary>
    Task<LiveRecoveryProofResult> RunRecoveryProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-12 dashboard / setup / routes / credentials / bootstrap proof.</summary>
    Task<LiveDashboardProofResult> RunDashboardProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-13 cluster topology / fencing / concurrent lock proof.</summary>
    Task<LiveClusterProofResult> RunClusterProofAsync(CancellationToken cancellationToken = default);

    /// <summary>ENV-14/15 commercial licensing entitlement proof (Free + signed paid + negatives).</summary>
    Task<LiveLicensingProofResult> RunLicensingProofAsync(
        string? signedEnvelopeJson = null,
        CancellationToken cancellationToken = default);

    /// <summary>ENV-15 mutation support matrix enumeration (declared support, not live CUD of every cell).</summary>
    Task<LiveMutationCoverageProofResult> RunMutationCoverageProofAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// ENV-15 dual-host bootstrap execute: near-empty remote target receives source managed schema.
    /// </summary>
    Task<LiveBootstrapExecuteProofResult> RunBootstrapExecuteProofAsync(
        Uri remoteEndpoint,
        string remoteApiKey,
        string expectedRemoteIdentity,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Generic remote mutation gateway remains unavailable (ENV-02…08 invariant).
    /// Narrow ENV-09 <c>mutation/step</c> is separate and replay-protected.
    /// </summary>
    bool IsRemoteMutationPossible();
}

public sealed record LiveValidationRuntimeStatus(
    string RuntimeLevel,
    bool IsRun,
    string LocalIdentity,
    string UmbracoVersion,
    string PackageVersion,
    IReadOnlyList<string> Capabilities,
    bool LiveValidationEnabled);

public sealed record LiveValidationSeedResult(
    bool Succeeded,
    IReadOnlyDictionary<string, int> SeededCounts,
    string Detail);

public sealed record LiveValidationMutationResult(
    bool Succeeded,
    string ChangeDescription,
    string AffectedStableKey);

public sealed record LiveDeterminismProofResult(
    bool Succeeded,
    Guid SnapshotAId,
    string SnapshotAFingerprint,
    Guid SnapshotBId,
    string SnapshotBFingerprint,
    bool AEqualsB,
    string SemanticChange,
    Guid SnapshotCId,
    string SnapshotCFingerprint,
    bool ANotEqualsC,
    string AffectedItemStableKey,
    string AffectedItemFingerprintBefore,
    string AffectedItemFingerprintAfter,
    IReadOnlyDictionary<string, CollectorTiming> CollectorTimings,
    string Detail);

public sealed record CollectorTiming(string Name, int ItemCount, long DurationMs, bool Succeeded);

public sealed record LiveRemoteProofResult(
    bool Succeeded,
    string SourceIdentity,
    string TargetIdentity,
    string SourceRuntimeLevel,
    string TargetRuntimeLevel,
    bool AuthenticationSucceeded,
    bool ProtocolCompatible,
    bool SchemaCompatible,
    bool FingerprintsValid,
    Guid? RemoteSnapshotId,
    string? RemoteStateFingerprint,
    string Detail);

public sealed record LiveNegativeProofResult(
    bool Succeeded,
    string Scenario,
    string ErrorCode,
    bool SnapshotAccepted,
    string Detail);

public sealed record LiveComparisonProofResult(
    bool Succeeded,
    Guid SourceSnapshotId,
    Guid TargetSnapshotId,
    string SourceFingerprint,
    string TargetFingerprint,
    string ComparisonFingerprint,
    int Added,
    int Modified,
    int Removed,
    int Unchanged,
    int Conflict,
    int Unknown,
    string? ProductState,
    string? ArticleState,
    string? LegacyPageState,
    string? FieldPath,
    string? FieldSourceValue,
    string? FieldTargetValue,
    string Detail);

public sealed record LiveDriftProofResult(
    bool Succeeded,
    string CleanStatus,
    int CleanFindings,
    string ModifiedStatus,
    string? ModifiedFieldPath,
    string? ModifiedExpected,
    string? ModifiedCurrent,
    string? AddedState,
    string? RemovedState,
    string AcknowledgementStatus,
    bool AcknowledgementPreserved,
    string ResolutionStatus,
    DateTimeOffset? ResolvedUtc,
    string BaselineChangeStatus,
    int BaselineHistoryCount,
    string Detail);

public sealed record LiveDependencyProofResult(
    bool Succeeded,
    Guid SnapshotAId,
    string GraphAFingerprint,
    Guid SnapshotBId,
    string GraphBFingerprint,
    bool Deterministic,
    int Nodes,
    int Edges,
    string ArticleStableKey,
    string CompositionStableKey,
    IReadOnlyList<string> ForwardDirect,
    IReadOnlyList<string> ReverseDirect,
    IReadOnlyList<string> ForwardTransitive,
    string? MissingStableKey,
    string? MissingType,
    string? MissingEvidence,
    bool RemoteMutationPossible,
    string Detail);

public sealed record LiveImpactProofResult(
    bool Succeeded,
    string? AdditiveItem,
    int AdditiveRiskScore,
    string? AdditiveRiskLevel,
    bool AdditiveBlocking,
    string? ModifiedItem,
    int ModifiedRiskScore,
    string? ModifiedRiskLevel,
    string ModifiedFactors,
    string? DestructiveItem,
    int DestructiveDirectDependents,
    int DestructiveTransitiveDependents,
    int DestructiveRiskScore,
    bool MissingDependencyBlocking,
    bool AccompanyingDependencyBlocking,
    int TotalChanges,
    int Info,
    int Low,
    int Medium,
    int High,
    int Critical,
    int Blocking,
    string OverallRisk,
    string PlanningReadiness,
    string ImpactFingerprintA,
    string ImpactFingerprintB,
    bool Deterministic,
    bool PersistenceOk,
    bool RemoteMutationPossible,
    string Detail);

public sealed record LivePlanningProofResult(
    bool Succeeded,
    IReadOnlyList<string> CreatePlanSteps,
    IReadOnlyList<string> DeletePlanSteps,
    string? ClosureUserSelected,
    IReadOnlyList<string> ClosureRequiredDependencies,
    bool UnsafeDeleteBlocked,
    string? UnsafeDeleteDependent,
    string PlanFingerprintA,
    string PlanFingerprintB,
    bool Deterministic,
    bool StepFingerprintsIdentical,
    bool PersistenceOk,
    string InitialFreshness,
    string ChangedFreshness,
    string? StaleReason,
    string PreflightStatus,
    IReadOnlyList<string> PreflightChecks,
    bool RemoteMutationPossible,
    long PlanDurationMs,
    string Detail);

public sealed record LiveApprovalProofResult(
    bool Succeeded,
    Guid? PlanId,
    string PlanFingerprint,
    string PreflightStatus,
    string? RequestedBy,
    string? ApprovedBy,
    string? ApprovalStatus,
    bool FingerprintMatch,
    string? ExecutionEligibility,
    string? RejectionStatus,
    string? RejectionReason,
    bool DestructiveAckRequired,
    bool DestructiveWithoutAckDenied,
    bool DestructiveWithAckApproved,
    bool StaleInvalidated,
    bool HistoricalApprovalRetained,
    string? PlanBFingerprint,
    bool ApprovalTransferredToPlanB,
    IReadOnlyList<string> AuditEvents,
    bool PersistenceOk,
    bool RemoteMutationPossible,
    long RequestDurationMs,
    long ApproveDurationMs,
    long EligibilityDurationMs,
    string Detail);

public sealed record LiveExecutionProofResult(
    bool Succeeded,
    Guid? CreateDeploymentId,
    string? CreatePlanFingerprint,
    string CreateStatus,
    bool CreateOk,
    bool DependencyCreateOk,
    bool UpdateOk,
    bool DeleteOk,
    bool OrderingOk,
    bool ApprovalEnforced,
    bool FingerprintEnforced,
    bool StaleProtected,
    bool PreconditionProtected,
    bool PartialFailureOk,
    bool FailFastOk,
    bool IdempotencyOk,
    bool LockOk,
    bool ReplayOk,
    bool PersistenceOk,
    bool AuditOk,
    bool ClientStepsRejected,
    bool GenericMutationDenied,
    IReadOnlyList<string> StepOrder,
    IReadOnlyList<string> AuditEvents,
    long ValidationDurationMs,
    long DeploymentDurationMs,
    long CreateDurationMs,
    long UpdateDurationMs,
    long DeleteDurationMs,
    string Detail);

public sealed record LiveVerificationProofResult(
    bool Succeeded,
    Guid? DeploymentId,
    string? DeploymentStatus,
    string? PlanFingerprint,
    string? DeploymentFingerprint,
    Guid? ObservedSnapshotId,
    string? ObservedSnapshotFingerprint,
    Guid? VerificationAId,
    string? VerificationAStatus,
    string? VerificationAFingerprint,
    Guid? VerificationBId,
    string? VerificationBStatus,
    string? VerificationBFingerprint,
    bool CreateOk,
    bool UpdateOk,
    bool DeleteOk,
    bool MultiStepOk,
    bool IndependentObservationOk,
    bool IntentionalMismatchOk,
    bool UnexpectedChangeOk,
    bool BrokenDependencyOk,
    bool PartialOk,
    bool ReverificationOk,
    bool DeterminismOk,
    bool PersistenceOk,
    bool TargetIdentityOk,
    bool NoMutationOk,
    bool BothRetained,
    int PlannedSteps,
    int Matched,
    int Mismatched,
    int Unexpected,
    int DependencyIssues,
    long SnapshotCaptureMs,
    long Verify10StepsMs,
    long UnexpectedChangeMs,
    long DependencyVerifyMs,
    long PersistenceMs,
    string Detail);

public sealed record LiveRecoveryProofResult(
    bool Succeeded,
    Guid? DeploymentId,
    string? DeploymentStatus,
    Guid? AssessmentId,
    string? AssessmentStatus,
    Guid? RecoveryPlanId,
    string? RecoveryPlanFingerprint,
    Guid? ExecutionId,
    string? ExecutionStatus,
    string? ExecutionFingerprint,
    Guid? VerificationId,
    string? VerificationStatus,
    bool UpdateRollbackOk,
    bool CreatedItemRemovalOk,
    bool DeletedItemRestorationOk,
    bool PartialDeploymentRecoveryOk,
    bool SubsequentChangeConflictOk,
    bool NewDependentConflictOk,
    bool IdentityMismatchOk,
    bool IdempotencyOk,
    bool PartialRecoveryFailureOk,
    bool IndependentVerificationMismatchOk,
    bool NoUnauthorizedMutationOk,
    long AssessDurationMs,
    long PlanDurationMs,
    long ExecuteDurationMs,
    long VerifyDurationMs,
    string Detail);

public sealed record LiveDashboardProofResult(
    bool Succeeded,
    bool DashboardAggregationOk,
    int EnvironmentCount,
    bool SetupRoundtripOk,
    bool RouteUpsertOk,
    bool CredentialRotateOneTimeOk,
    bool CredentialGetHasNoSecretOk,
    bool BootstrapPreviewOk,
    string? BootstrapReadiness,
    long DashboardDurationMs,
    long SetupDurationMs,
    long RouteDurationMs,
    long CredentialDurationMs,
    long BootstrapDurationMs,
    string Detail);

public sealed record LiveClusterProofResult(
    bool Succeeded,
    bool SingleNodeOk,
    bool MultiNodeTopologyOk,
    bool NodeIdentityDistinctOk,
    bool ConcurrentLockRejectedOk,
    bool LeaseTransferFenceOk,
    bool StaleOwnerDeniedOk,
    bool MixedVersionBlockedOk,
    bool UnknownHealthNotHealthyOk,
    string? ClusterMode,
    string? TopologyConfidence,
    int ObservedNodeCount,
    long DurationMs,
    string Detail);

public sealed record LiveLicensingProofResult(
    bool Succeeded,
    bool FreeDashboardAllowed,
    bool PaidDeniedWithoutLicense,
    bool SignedProfessionalActivated,
    bool PaidAllowedWithLicense,
    bool InvalidSignatureRejected,
    bool WrongProductRejected,
    bool ExpiredRejected,
    bool ClearedBackToFree,
    string? Edition,
    string Detail);

public sealed record LiveMutationCoverageProofResult(
    bool Succeeded,
    IReadOnlyList<string> SupportedCreateUpdateDelete,
    IReadOnlyList<string> NotSupported,
    bool USyncAssemblyAbsent,
    string Detail);

public sealed record LiveBootstrapExecuteProofResult(
    bool Succeeded,
    bool PreviewOk,
    bool PlanOk,
    bool ApproveOk,
    bool ExecuteOk,
    bool VerifyOk,
    int PlannedSteps,
    string? PlanFingerprint,
    string? DeploymentStatus,
    string? VerificationStatus,
    string Detail);
