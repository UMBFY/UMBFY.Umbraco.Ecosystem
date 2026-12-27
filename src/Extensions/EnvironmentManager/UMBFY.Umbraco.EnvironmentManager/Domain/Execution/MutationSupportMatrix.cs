using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Explicit V1 mutation support. Unsupported operations must be Blocked, never faked.</summary>
public static class MutationSupportMatrix
{
    public static bool IsSupported(SnapshotItemKind kind, PlanOperation operation) =>
        (kind, operation) switch
        {
            // Composition rows are projections of the owning content type. Create/update is recorded
            // on the plan and applied when that owner is saved; there is no standalone composition store.
            // Domain CUD requires site/root binding context not available as a safe standalone V1 mutation.
            (SnapshotItemKind.DocumentType, PlanOperation.Create) => true,
            (SnapshotItemKind.DocumentType, PlanOperation.Update) => true,
            (SnapshotItemKind.DocumentType, PlanOperation.Delete) => true,
            (SnapshotItemKind.ElementType, PlanOperation.Create) => true,
            (SnapshotItemKind.ElementType, PlanOperation.Update) => true,
            (SnapshotItemKind.ElementType, PlanOperation.Delete) => true,
            (SnapshotItemKind.DataType, PlanOperation.Create) => true,
            (SnapshotItemKind.DataType, PlanOperation.Update) => true,
            (SnapshotItemKind.DataType, PlanOperation.Delete) => true,
            (SnapshotItemKind.Template, PlanOperation.Create) => true,
            (SnapshotItemKind.Template, PlanOperation.Update) => true,
            (SnapshotItemKind.Template, PlanOperation.Delete) => true,
            (SnapshotItemKind.DictionaryItem, PlanOperation.Create) => true,
            (SnapshotItemKind.DictionaryItem, PlanOperation.Update) => true,
            (SnapshotItemKind.DictionaryItem, PlanOperation.Delete) => true,
            (SnapshotItemKind.Language, PlanOperation.Create) => true,
            (SnapshotItemKind.Language, PlanOperation.Update) => true,
            (SnapshotItemKind.Language, PlanOperation.Delete) => true,
            (SnapshotItemKind.Content or SnapshotItemKind.Media, PlanOperation.Create or PlanOperation.Update or PlanOperation.Delete) => true,
            (_, PlanOperation.NoOp) => true,
            _ => false,
        };

    public static string CapabilityName(SnapshotItemKind kind) =>
        kind switch
        {
            SnapshotItemKind.DocumentType => "SchemaMutation.DocumentType",
            SnapshotItemKind.ElementType => "SchemaMutation.ElementType",
            SnapshotItemKind.Composition => "SchemaMutation.Composition",
            SnapshotItemKind.DataType => "SchemaMutation.DataType",
            SnapshotItemKind.Template => "SchemaMutation.Template",
            SnapshotItemKind.DictionaryItem => "SchemaMutation.DictionaryItem",
            SnapshotItemKind.Language => "SchemaMutation.Language",
            SnapshotItemKind.Domain => "SchemaMutation.Domain",
            SnapshotItemKind.Content => "ContentMutation.Content",
            SnapshotItemKind.Media => "ContentMutation.Media",
            _ => "SchemaMutation.Unsupported",
        };
}
