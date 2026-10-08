using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Maps recovery operations onto ENV-09 <see cref="MutationSupportMatrix"/> semantics.
/// RestoreDeleted → Create, RestoreModified → Update, RemoveCreated → Delete.
/// Composition and Domain remain unsupported for standalone CUD in V1.
/// </summary>
public static class RecoveryRestoreSupport
{
    public static bool CanRestore(SnapshotItemKind kind, RecoveryOperation op)
    {
        PlanOperation? mapped = MapToPlanOperation(op);
        if (mapped is null)
        {
            return op is RecoveryOperation.NoOp or RecoveryOperation.Blocked;
        }

        return MutationSupportMatrix.IsSupported(kind, mapped.Value);
    }

    public static PlanOperation? MapToPlanOperation(RecoveryOperation op) =>
        op switch
        {
            RecoveryOperation.RestoreDeleted => PlanOperation.Create,
            RecoveryOperation.RestoreModified => PlanOperation.Update,
            RecoveryOperation.RemoveCreated => PlanOperation.Delete,
            RecoveryOperation.NoOp => PlanOperation.NoOp,
            _ => null,
        };

    public static string UnsupportedReason(SnapshotItemKind kind, RecoveryOperation op)
    {
        PlanOperation? mapped = MapToPlanOperation(op);
        string capability = MutationSupportMatrix.CapabilityName(kind);
        if (mapped is null)
        {
            return $"Recovery operation {op} is not restorable for {kind} ({capability}).";
        }

        return $"Recovery {op} maps to {mapped} which is unsupported for {kind} ({capability}).";
    }
}
