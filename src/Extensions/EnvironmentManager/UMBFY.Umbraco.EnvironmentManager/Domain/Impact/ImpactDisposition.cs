namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Whether a finding is advisory or blocks automatic planning.</summary>
public enum ImpactDisposition
{
    Advisory = 0,
    Blocking = 1,
}
