namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Why a difference/step was included in the plan.</summary>
public enum SelectionReason
{
    UserSelected = 0,
    RequiredDependency = 1,
    FullComparison = 2,
}
