namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Intended recovery mutation semantics. No generic Sync.</summary>
public enum RecoveryOperation
{
    RestoreDeleted = 0,
    RestoreModified = 1,
    RemoveCreated = 2,
    NoOp = 3,
    Blocked = 4,
}
