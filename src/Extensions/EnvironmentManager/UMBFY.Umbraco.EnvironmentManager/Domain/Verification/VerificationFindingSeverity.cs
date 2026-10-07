namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

/// <summary>Observational finding severity — distinct from ENV-06 predictive risk.</summary>
public enum VerificationFindingSeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
    Critical = 3,
}
