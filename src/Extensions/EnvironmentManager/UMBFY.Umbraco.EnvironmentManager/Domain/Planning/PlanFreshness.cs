namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public enum FreshnessState
{
    Fresh = 0,
    SourceChanged = 1,
    TargetChanged = 2,
    BothChanged = 3,
    IdentityMismatch = 4,
}

public sealed class PlanFreshnessResult
{
    public PlanFreshnessResult(
        FreshnessState state,
        string? reason,
        string plannedSourceFingerprint,
        string plannedTargetFingerprint,
        string? currentSourceFingerprint,
        string? currentTargetFingerprint,
        string? plannedTargetIdentity = null,
        string? currentTargetIdentity = null)
    {
        State = state;
        Reason = reason;
        PlannedSourceFingerprint = plannedSourceFingerprint;
        PlannedTargetFingerprint = plannedTargetFingerprint;
        CurrentSourceFingerprint = currentSourceFingerprint;
        CurrentTargetFingerprint = currentTargetFingerprint;
        PlannedTargetIdentity = plannedTargetIdentity;
        CurrentTargetIdentity = currentTargetIdentity;
    }

    public FreshnessState State { get; }
    public string? Reason { get; }
    public string PlannedSourceFingerprint { get; }
    public string PlannedTargetFingerprint { get; }
    public string? CurrentSourceFingerprint { get; }
    public string? CurrentTargetFingerprint { get; }
    public string? PlannedTargetIdentity { get; }
    public string? CurrentTargetIdentity { get; }

    public bool IsFresh => State == FreshnessState.Fresh;
}
