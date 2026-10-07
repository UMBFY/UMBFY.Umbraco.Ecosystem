namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Aggregate impact assessment for a comparison.</summary>
public sealed class ImpactSummary
{
    public ImpactSummary(
        int totalChanges,
        int info,
        int low,
        int medium,
        int high,
        int critical,
        int blocking,
        int advisory,
        int destructiveChanges,
        int missingDependencies,
        int affectedDependents,
        int conflicts,
        int unknown,
        ImpactRiskLevel overallRisk,
        PlanningReadiness planningReadiness,
        IReadOnlyDictionary<string, int> byKind,
        IReadOnlyDictionary<string, int> byDifferenceState,
        IReadOnlyDictionary<string, int> byChangeNature)
    {
        TotalChanges = totalChanges;
        Info = info;
        Low = low;
        Medium = medium;
        High = high;
        Critical = critical;
        Blocking = blocking;
        Advisory = advisory;
        DestructiveChanges = destructiveChanges;
        MissingDependencies = missingDependencies;
        AffectedDependents = affectedDependents;
        Conflicts = conflicts;
        Unknown = unknown;
        OverallRisk = overallRisk;
        PlanningReadiness = planningReadiness;
        ByKind = byKind;
        ByDifferenceState = byDifferenceState;
        ByChangeNature = byChangeNature;
    }

    public int TotalChanges { get; }
    public int Info { get; }
    public int Low { get; }
    public int Medium { get; }
    public int High { get; }
    public int Critical { get; }
    public int Blocking { get; }
    public int Advisory { get; }
    public int DestructiveChanges { get; }
    public int MissingDependencies { get; }
    public int AffectedDependents { get; }
    public int Conflicts { get; }
    public int Unknown { get; }
    public ImpactRiskLevel OverallRisk { get; }
    public PlanningReadiness PlanningReadiness { get; }
    public IReadOnlyDictionary<string, int> ByKind { get; }
    public IReadOnlyDictionary<string, int> ByDifferenceState { get; }
    public IReadOnlyDictionary<string, int> ByChangeNature { get; }
}
