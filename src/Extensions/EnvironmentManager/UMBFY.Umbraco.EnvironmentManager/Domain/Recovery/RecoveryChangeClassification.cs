namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Three-way classification of a managed-state change relative to the original deployment.</summary>
public enum RecoveryChangeClassification
{
    Applied = 0,
    Unapplied = 1,
    Subsequent = 2,
    Conflict = 3,
}
