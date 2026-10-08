using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;

/// <summary>
/// Pure bootstrap candidate evaluation. No Umbraco or persistence dependencies.
/// </summary>
public static class BootstrapCandidateEvaluator
{
    /// <summary>Managed schema kinds considered for empty/near-empty target detection.</summary>
    public static readonly SnapshotItemKind[] ManagedSchemaKinds =
    [
        SnapshotItemKind.DocumentType,
        SnapshotItemKind.ElementType,
        SnapshotItemKind.DataType,
        SnapshotItemKind.Template,
        SnapshotItemKind.DictionaryItem,
        SnapshotItemKind.Language,
    ];

    public static int CountManagedItems(EnvironmentSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return 0;
        }

        return snapshot.Items.Count(i => ManagedSchemaKinds.Contains(i.Kind));
    }

    public static IReadOnlyDictionary<SnapshotItemKind, int> CountByKind(EnvironmentSnapshot? snapshot)
    {
        if (snapshot is null)
        {
            return new Dictionary<SnapshotItemKind, int>();
        }

        return snapshot.Items
            .GroupBy(i => i.Kind)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public static BootstrapPreview Evaluate(
        ManagedEnvironment source,
        ManagedEnvironment target,
        EnvironmentSnapshot? sourceSnapshot,
        EnvironmentSnapshot? targetSnapshot,
        EnvironmentCapabilitySet sourceCapabilities,
        EnvironmentCapabilitySet targetCapabilities,
        int nearZeroThreshold,
        IReadOnlyList<string>? unsupportedRequiredOperations = null)
    {
        List<string> blockers = [];
        List<string> warnings = [];
        IReadOnlyList<string> unsupported = unsupportedRequiredOperations ?? Array.Empty<string>();

        if (source.Id == target.Id)
        {
            blockers.Add("Source and target environments must differ.");
        }

        int sourceManaged = CountManagedItems(sourceSnapshot);
        int targetManaged = CountManagedItems(targetSnapshot);
        var sourceCounts = CountByKind(sourceSnapshot);
        var targetCounts = CountByKind(targetSnapshot);

        if (sourceSnapshot is null || sourceSnapshot.Status != SnapshotCaptureStatus.Completed)
        {
            blockers.Add("Source snapshot is missing or not Completed.");
        }

        if (targetSnapshot is null || targetSnapshot.Status != SnapshotCaptureStatus.Completed)
        {
            blockers.Add("Target snapshot is missing or not Completed.");
        }

        if (!source.IsEnabled || !target.IsEnabled)
        {
            blockers.Add("Source and target environments must be enabled.");
        }

        if (source.Connection.Status is not (ConnectionStatus.Healthy or ConnectionStatus.Degraded)
            && source.Type != EnvironmentType.Local)
        {
            warnings.Add($"Source connection status is {source.Connection.Status}.");
        }

        if (target.Connection.Status is not (ConnectionStatus.Healthy or ConnectionStatus.Degraded)
            && target.Type != EnvironmentType.Local)
        {
            warnings.Add($"Target connection status is {target.Connection.Status}.");
        }

        if (!string.IsNullOrWhiteSpace(target.Connection.ExpectedRemoteIdentity)
            && !string.IsNullOrWhiteSpace(target.Connection.VerifiedRemoteIdentity)
            && !string.Equals(
                target.Connection.ExpectedRemoteIdentity,
                target.Connection.VerifiedRemoteIdentity,
                StringComparison.Ordinal))
        {
            blockers.Add("Target identity mismatch between expected and verified remote identity.");
        }

        if (sourceCapabilities.Capabilities.Count == 0)
        {
            warnings.Add("Source has no discovered capabilities yet; re-probe recommended.");
        }
        else if (!sourceCapabilities.Supports(EnvironmentCapabilityKind.Snapshot)
            || !sourceCapabilities.Supports(EnvironmentCapabilityKind.Compare)
            || !sourceCapabilities.Supports(EnvironmentCapabilityKind.Plan)
            || !sourceCapabilities.Supports(EnvironmentCapabilityKind.Promotion))
        {
            blockers.Add("Source is missing required Snapshot/Compare/Plan/Promotion capabilities.");
        }

        if (targetCapabilities.Capabilities.Count == 0)
        {
            warnings.Add("Target has no discovered capabilities yet; re-probe recommended.");
        }
        else if (!targetCapabilities.Supports(EnvironmentCapabilityKind.Snapshot)
            || !targetCapabilities.Supports(EnvironmentCapabilityKind.Promotion))
        {
            blockers.Add("Target is missing required Snapshot/Promotion capabilities.");
        }

        if (unsupported.Count > 0)
        {
            blockers.Add("Unsupported required operations are present for bootstrap.");
        }

        bool nearEmptyTarget = targetManaged <= nearZeroThreshold;
        bool sourceHasItems = sourceManaged > 0;
        bool isCandidate = nearEmptyTarget && sourceHasItems && blockers.Count == 0;

        if (!nearEmptyTarget)
        {
            // Target already has managed schema — not a fresh bootstrap candidate.
            return new BootstrapPreview(
                source.Id,
                target.Id,
                sourceSnapshot?.SnapshotId,
                targetSnapshot?.SnapshotId,
                sourceCounts,
                targetCounts,
                sourceManaged,
                targetManaged,
                isBootstrapCandidate: false,
                BootstrapReadiness.NotCandidate,
                unsupported,
                ["Target already contains managed schema items; use normal promotion planning."],
                warnings);
        }

        if (!sourceHasItems)
        {
            return new BootstrapPreview(
                source.Id,
                target.Id,
                sourceSnapshot?.SnapshotId,
                targetSnapshot?.SnapshotId,
                sourceCounts,
                targetCounts,
                sourceManaged,
                targetManaged,
                isBootstrapCandidate: false,
                BootstrapReadiness.NotCandidate,
                unsupported,
                ["Source has no managed schema items to bootstrap."],
                warnings);
        }

        BootstrapReadiness readiness = blockers.Count > 0
            ? BootstrapReadiness.Blocked
            : BootstrapReadiness.ReadyForReview;

        return new BootstrapPreview(
            source.Id,
            target.Id,
            sourceSnapshot?.SnapshotId,
            targetSnapshot?.SnapshotId,
            sourceCounts,
            targetCounts,
            sourceManaged,
            targetManaged,
            isBootstrapCandidate: isCandidate,
            readiness,
            unsupported,
            blockers,
            warnings);
    }
}
