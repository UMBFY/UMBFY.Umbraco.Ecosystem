namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>V1 execution behavioral policy. Controllers must not hard-code these rules.</summary>
public sealed class ExecutionPolicy
{
    public ExecutionPolicy(
        string policyVersion,
        bool failFast = true,
        bool sequentialOnly = true,
        TimeSpan? lockLease = null,
        TimeSpan? staleLockThreshold = null,
        bool requireProductionConfirmation = true)
    {
        PolicyVersion = string.IsNullOrWhiteSpace(policyVersion) ? ExecutionPolicyVersion.CurrentLabel : policyVersion.Trim();
        FailFast = failFast;
        SequentialOnly = sequentialOnly;
        LockLease = lockLease ?? TimeSpan.FromHours(2);
        StaleLockThreshold = staleLockThreshold ?? TimeSpan.FromHours(6);
        RequireProductionConfirmation = requireProductionConfirmation;
    }

    public static ExecutionPolicy Default { get; } = new(ExecutionPolicyVersion.CurrentLabel);

    public string PolicyVersion { get; }
    public bool FailFast { get; }
    public bool SequentialOnly { get; }
    public TimeSpan LockLease { get; }
    public TimeSpan StaleLockThreshold { get; }
    public bool RequireProductionConfirmation { get; }
}
