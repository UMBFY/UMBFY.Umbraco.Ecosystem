namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// Commercial capability keys for Site Transfer.
/// Issued licences contain these keys, so they keep the former package name.
/// Distinct from remote protocol <c>EnvironmentCapabilityKind</c> discovery.
/// </summary>
public static class SiteTransferCapabilities
{
    public const string PolicyVersion = "env-manager-entitlements-v1";

    public const string Dashboard = "EnvironmentManager.Dashboard";
    public const string ConnectionDiagnostics = "EnvironmentManager.ConnectionDiagnostics";
    public const string Snapshots = "EnvironmentManager.Snapshots";
    public const string Compare = "EnvironmentManager.Compare";
    public const string DriftBasic = "EnvironmentManager.Drift.Basic";
    public const string PromotionPlan = "Promotion.Plan.Create";
    public const string PromotionExecute = "Promotion.Execute";
    public const string BootstrapExecute = "Bootstrap.Execute";
    public const string Verification = "Verification.Execute";
    public const string RecoveryExecute = "Recovery.Execute";
    public const string MultiEnvironment = "EnvironmentManager.MultiEnvironment";
    public const string ApprovalAdvanced = "Approval.Advanced";
    public const string ClusterAdvanced = "Cluster.Advanced";
    public const string GovernanceAdvanced = "Governance.Advanced";
    public const string EnterpriseHooks = "Enterprise.IntegrationHooks";

    public static IReadOnlyList<string> All { get; } =
    [
        Dashboard,
        ConnectionDiagnostics,
        Snapshots,
        Compare,
        DriftBasic,
        PromotionPlan,
        PromotionExecute,
        BootstrapExecute,
        Verification,
        RecoveryExecute,
        MultiEnvironment,
        ApprovalAdvanced,
        ClusterAdvanced,
        GovernanceAdvanced,
        EnterpriseHooks,
    ];
}
