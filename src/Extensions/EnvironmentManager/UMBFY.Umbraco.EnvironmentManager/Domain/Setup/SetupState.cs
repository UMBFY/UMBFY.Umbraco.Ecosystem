namespace UMBFY.Umbraco.EnvironmentManager.Domain.Setup;

/// <summary>Singleton setup progress for the local Environment Manager installation.</summary>
public sealed class SetupState
{
    public SetupState(
        IReadOnlyList<SetupStep> completedSteps,
        DateTimeOffset updatedUtc,
        DateTimeOffset? completedUtc = null)
    {
        CompletedSteps = (completedSteps ?? Array.Empty<SetupStep>())
            .Distinct()
            .OrderBy(s => (int)s)
            .ToArray();
        UpdatedUtc = updatedUtc;
        CompletedUtc = completedUtc;
    }

    public static SetupState Empty { get; } = new([], DateTimeOffset.UnixEpoch);

    public IReadOnlyList<SetupStep> CompletedSteps { get; }

    public DateTimeOffset UpdatedUtc { get; }

    public DateTimeOffset? CompletedUtc { get; }

    public bool IsIncomplete =>
        !CompletedSteps.Contains(SetupStep.Completed);

    public SetupState WithSteps(IEnumerable<SetupStep> steps, DateTimeOffset updatedUtc)
    {
        SetupStep[] distinct = (steps ?? Array.Empty<SetupStep>()).Distinct().ToArray();
        DateTimeOffset? completedUtc = distinct.Contains(SetupStep.Completed)
            ? CompletedUtc ?? updatedUtc
            : null;
        return new SetupState(distinct, updatedUtc, completedUtc);
    }
}
