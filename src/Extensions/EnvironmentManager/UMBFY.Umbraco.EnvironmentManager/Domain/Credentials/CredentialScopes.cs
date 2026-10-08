namespace UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

/// <summary>
/// ENV-12 credential scope names advertised for ApiKey auth.
/// V1 grants the full fixed list to every active ApiKey credential.
/// </summary>
public static class CredentialScopes
{
    public const string IdentityRead = "identity:read";
    public const string HealthRead = "health:read";
    public const string CapabilitiesRead = "capabilities:read";
    public const string SnapshotRead = "snapshot:read";
    public const string SnapshotCapture = "snapshot:capture";
    public const string CompareRead = "compare:read";
    public const string DriftRead = "drift:read";
    public const string DependenciesRead = "dependencies:read";
    public const string ImpactRead = "impact:read";
    public const string PlanRead = "plan:read";
    public const string ApprovalRead = "approval:read";
    public const string ApprovalDecide = "approval:decide";
    public const string PromotionExecute = "promotion:execute";
    public const string MutationStep = "mutation:step";
    public const string VerificationRead = "verification:read";
    public const string RecoveryExecute = "recovery:execute";
    public const string DashboardRead = "dashboard:read";

    /// <summary>All scopes granted for V1 ApiKey credentials.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        IdentityRead,
        HealthRead,
        CapabilitiesRead,
        SnapshotRead,
        SnapshotCapture,
        CompareRead,
        DriftRead,
        DependenciesRead,
        ImpactRead,
        PlanRead,
        ApprovalRead,
        ApprovalDecide,
        PromotionExecute,
        MutationStep,
        VerificationRead,
        RecoveryExecute,
        DashboardRead,
    ];
}
