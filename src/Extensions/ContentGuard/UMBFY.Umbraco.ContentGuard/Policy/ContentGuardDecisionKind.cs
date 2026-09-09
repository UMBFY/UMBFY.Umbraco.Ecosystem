namespace UMBFY.Umbraco.ContentGuard.Policy;

/// <summary>
/// Shared decision severity for Content Guard destructive/publish guards.
/// </summary>
public enum ContentGuardDecisionKind
{
    /// <summary>No dependencies that require intervention.</summary>
    Safe = 0,

    /// <summary>Dependencies exist; operation may proceed with warning (Warn policy).</summary>
    Warning = 1,

    /// <summary>Operation must not proceed without a valid confirmation (RequireConfirmation).</summary>
    RequiresConfirmation = 2,

    /// <summary>Operation must not proceed (Block policy or hard fail-safe).</summary>
    Blocked = 3,

    /// <summary>Safety cannot be determined (untrusted index / lookup failure).</summary>
    Indeterminate = 4,
}
