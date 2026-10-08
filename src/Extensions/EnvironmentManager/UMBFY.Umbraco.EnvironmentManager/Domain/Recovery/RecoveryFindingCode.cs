namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Stable recovery finding codes used in assessment and plan artifacts.</summary>
public static class RecoveryFindingCode
{
    public const string TargetChangedAfterDeployment = nameof(TargetChangedAfterDeployment);
    public const string OriginalObjectModified = nameof(OriginalObjectModified);
    public const string NewDependentIntroduced = nameof(NewDependentIntroduced);
    public const string RequiredDependencyMissing = nameof(RequiredDependencyMissing);
    public const string IdentityMismatch = nameof(IdentityMismatch);
    public const string SnapshotIntegrityFailure = nameof(SnapshotIntegrityFailure);
    public const string UnsupportedRestoreOperation = nameof(UnsupportedRestoreOperation);
    public const string ConcurrentDeployment = nameof(ConcurrentDeployment);
    public const string AmbiguousExecutionOutcome = nameof(AmbiguousExecutionOutcome);
    public const string UnsafeDeletion = nameof(UnsafeDeletion);
    public const string RecoveryBaselineMissing = nameof(RecoveryBaselineMissing);
    public const string AppliedChange = nameof(AppliedChange);
    public const string UnappliedChange = nameof(UnappliedChange);
    public const string SubsequentChange = nameof(SubsequentChange);
    public const string Conflict = nameof(Conflict);
}
