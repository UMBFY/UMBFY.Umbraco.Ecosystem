namespace UMBFY.Umbraco.SiteTransfer;

public static class SiteTransferConstants
{
    public const string PackageId = "UMBFY.Umbraco.SiteTransfer";
    public const string PackageTitle = "UMBFY Site Transfer";
    public const string AliasPrefix = "UMBFY.SiteTransfer.";

    /// <summary>
    /// Backoffice section alias. Must stay identical to <c>UMBFY_SITE_TRANSFER_SECTION_ALIAS</c> in
    /// <c>Client/src/constants.ts</c>: the manifest declares the section, and this grants a user group access to it.
    /// A mismatch leaves the section registered but invisible.
    /// </summary>
    public const string SectionAlias = AliasPrefix + "Section";

    public const string StaticAssetsPath = "/App_Plugins/UMBFY.SiteTransfer/";
    public const string OptionsSectionName = "UMBFY:SiteTransfer";
    // Tables, and the purpose stored keys are encrypted for, keep the former package name (ADR-0033).
    public const string EnvironmentsTableName = "umbfyEnvironmentManagerEnvironments";
    public const string CredentialsTableName = "umbfyEnvironmentManagerCredentials";
    public const string SnapshotsTableName = "umbfyEnvironmentManagerSnapshots";
    public const string SnapshotItemsTableName = "umbfyEnvironmentManagerSnapshotItems";
    public const string ComparisonsTableName = "umbfyEnvironmentManagerComparisons";
    public const string ComparisonDifferencesTableName = "umbfyEnvironmentManagerComparisonDifferences";
    public const string BaselinesTableName = "umbfyEnvironmentManagerBaselines";
    public const string BaselineHistoryTableName = "umbfyEnvironmentManagerBaselineHistory";
    public const string DriftChecksTableName = "umbfyEnvironmentManagerDriftChecks";
    public const string DriftFindingsTableName = "umbfyEnvironmentManagerDriftFindings";
    public const string DriftEventsTableName = "umbfyEnvironmentManagerDriftEvents";
    public const string DependencyAnalysesTableName = "umbfyEnvironmentManagerDependencyAnalyses";
    public const string ImpactAnalysesTableName = "umbfyEnvironmentManagerImpactAnalyses";
    public const string PromotionPlansTableName = "umbfyEnvironmentManagerPromotionPlans";
    public const string ApprovalRequestsTableName = "umbfyEnvironmentManagerApprovalRequests";
    public const string ApiRoutePrefix = "umbfy/site-transfer";
    public const int DefaultMaxComparisonFieldDifferences = 200;
    public const int DefaultMaxComparisonSnapshotItems = 50_000;
    public const int MaxAcknowledgementNoteLength = 1000;
    public const int DefaultMaxDependencyNodes = 50_000;
    public const int DefaultMaxDependencyEdges = 200_000;

    /// <summary>Read-only inter-environment protocol route (outside Management API cookie auth).</summary>
    public const string RemoteProtocolRoutePrefix = "umbraco/umbfy/site-transfer/v1";

    public const string ApiKeyHeaderName = "X-UMBFY-EM-ApiKey";
    public const string CredentialReferencePrefix = "envcred:";
    public const string DataProtectionPurpose = "UMBFY.EnvironmentManager.Credentials.v1";
    public const int DefaultSnapshotRetentionCount = 20;
    public const string DeploymentsTableName = "umbfyEnvironmentManagerDeployments";
    public const string DeploymentLocksTableName = "umbfyEnvironmentManagerDeploymentLocks";
    public const string RemoteExecutionReceiptsTableName = "umbfyEnvironmentManagerRemoteReceipts";
    public const string VerificationsTableName = "umbfyEnvironmentManagerVerifications";
    public const string RecoveryAssessmentsTableName = "umbfyEnvironmentManagerRecoveryAssessments";
    public const string RecoveryPlansTableName = "umbfyEnvironmentManagerRecoveryPlans";
    public const string RecoveryExecutionsTableName = "umbfyEnvironmentManagerRecoveryExecutions";
    public const string RecoveryApprovalsTableName = "umbfyEnvironmentManagerRecoveryApprovals";
    public const string PromotionRoutesTableName = "umbfyEnvironmentManagerPromotionRoutes";
    public const string CredentialAuditsTableName = "umbfyEnvironmentManagerCredentialAudits";
    public const string SetupStateTableName = "umbfyEnvironmentManagerSetupState";
    public const string ClusterNodesTableName = "umbfyEnvironmentManagerClusterNodes";
    public const string LocalSettingsTableName = "umbfyEnvironmentManagerLocalSettings";

    /// <summary>
    /// Sentinel environment id for inbound RemoteProtocol API keys stored in the credentials table.
    /// Distinct from registered peer environments; never used as a promotion source/target.
    /// </summary>
    public static readonly Guid LocalInboundCredentialEnvironmentId = Guid.Empty;

    /// <summary>
    /// As <see cref="LocalInboundCredentialEnvironmentId"/>, for the key that only reads. The older id keeps the
    /// key that can deploy, because that is what keys handed out before the split could do.
    /// </summary>
    public static readonly Guid LocalInboundReadCredentialEnvironmentId = new("e0a11b0d-0000-4000-8000-000000000001");

    /// <summary>True for this site's own inbound keys, which belong to no registered environment.</summary>
    public static bool IsInboundCredential(Guid environmentId) =>
        environmentId == LocalInboundCredentialEnvironmentId || environmentId == LocalInboundReadCredentialEnvironmentId;

    public const int DefaultDashboardRecentTake = 20;
    public const int BootstrapNearZeroManagedItemThreshold = 2;

    /// <summary>Heartbeats older than this are marked Stale and never reported as Healthy.</summary>
    public static readonly TimeSpan DefaultNodeHeartbeatStale = TimeSpan.FromMinutes(2);

    /// <summary>
    /// A node silent for longer than this is treated as gone rather than stale, and no longer counts
    /// towards the cluster topology.
    /// </summary>
    /// <remarks>
    /// Generous on purpose: well beyond a restart, a deployment or a slow recycle, so a node that is
    /// merely down still counts as a peer and promotion safety does not quietly relax.
    /// </remarks>
    public static readonly TimeSpan DefaultNodeHeartbeatExpiry = TimeSpan.FromHours(1);
}
