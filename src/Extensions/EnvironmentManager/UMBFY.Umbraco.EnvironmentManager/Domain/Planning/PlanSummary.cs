using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public sealed class PlanSummary
{
    public PlanSummary(
        int totalSteps,
        int creates,
        int updates,
        int deletes,
        int destructiveSteps,
        int info,
        int low,
        int medium,
        int high,
        int critical,
        int warnings,
        int blockers,
        int userSelected,
        int dependencyIncluded,
        ImpactRiskLevel overallRisk)
    {
        TotalSteps = totalSteps;
        Creates = creates;
        Updates = updates;
        Deletes = deletes;
        DestructiveSteps = destructiveSteps;
        Info = info;
        Low = low;
        Medium = medium;
        High = high;
        Critical = critical;
        Warnings = warnings;
        Blockers = blockers;
        UserSelected = userSelected;
        DependencyIncluded = dependencyIncluded;
        OverallRisk = overallRisk;
    }

    public int TotalSteps { get; }
    public int Creates { get; }
    public int Updates { get; }
    public int Deletes { get; }
    public int DestructiveSteps { get; }
    public int Info { get; }
    public int Low { get; }
    public int Medium { get; }
    public int High { get; }
    public int Critical { get; }
    public int Warnings { get; }
    public int Blockers { get; }
    public int UserSelected { get; }
    public int DependencyIncluded { get; }
    public ImpactRiskLevel OverallRisk { get; }
}
