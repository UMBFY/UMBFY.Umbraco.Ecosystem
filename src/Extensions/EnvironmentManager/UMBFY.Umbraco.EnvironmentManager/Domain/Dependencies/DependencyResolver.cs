using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Resolves extracted references against a snapshot index.
/// Strong identity first; logical identity with explicit confidence; never fuzzy.
/// </summary>
public static class DependencyResolver
{
    public static DependencyEdge Resolve(DependencyReference reference, DependencySnapshotIndex index)
    {
        if (reference.IsInvalid)
        {
            return new DependencyEdge(
                reference.SourceStableKey,
                reference.TargetStableKeyHint ?? $"{reference.Type}:invalid",
                reference.Type,
                reference.Requirement,
                DependencyResolution.Invalid,
                MatchConfidence.None,
                reference.EvidencePath,
                detail: reference.Detail);
        }

        if (reference.IsUnsupported)
        {
            return new DependencyEdge(
                reference.SourceStableKey,
                reference.TargetStableKeyHint ?? $"{reference.Type}:unsupported",
                reference.Type,
                reference.Requirement,
                DependencyResolution.Unsupported,
                MatchConfidence.None,
                reference.EvidencePath,
                detail: reference.Detail);
        }

        // 1) Strong stable-key hint
        if (!string.IsNullOrWhiteSpace(reference.TargetStableKeyHint) &&
            index.TryGetByStableKey(reference.TargetStableKeyHint, out SnapshotItem? byHint) &&
            byHint is not null)
        {
            return Resolved(reference, byHint, MatchConfidence.Strong);
        }

        // 2) Strong key + expected kind (or composition dual-kind)
        if (reference.TargetKey is Guid key)
        {
            IReadOnlyList<SnapshotItem> byKey = ResolveByKey(key, reference.ExpectedTargetKind, reference.Type, index);
            if (byKey.Count == 1)
            {
                return Resolved(reference, byKey[0], MatchConfidence.Strong);
            }

            if (byKey.Count > 1)
            {
                return Ambiguous(reference, byKey);
            }

            // Key not found — try logical alias if present (cross-environment style within same snapshot rare)
            if (!string.IsNullOrWhiteSpace(reference.TargetLogicalAlias))
            {
                IReadOnlyList<SnapshotItem> byAlias = ResolveByAlias(
                    reference.TargetLogicalAlias,
                    reference.ExpectedTargetKind,
                    reference.Type,
                    index);
                if (byAlias.Count == 1)
                {
                    return Resolved(reference, byAlias[0], MatchConfidence.Logical);
                }

                if (byAlias.Count > 1)
                {
                    return Ambiguous(reference, byAlias);
                }
            }

            string missingKey = reference.ExpectedTargetKind is SnapshotItemKind kind
                ? SnapshotItemFactory.BuildKeyIdentity(kind, key)
                : reference.Type == DependencyType.Composition
                    ? SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key)
                    : $"unknown:{key:D}";

            return Missing(reference, missingKey, reference.TargetLogicalAlias);
        }

        // 3) Logical alias only
        if (!string.IsNullOrWhiteSpace(reference.TargetLogicalAlias))
        {
            IReadOnlyList<SnapshotItem> byAlias = ResolveByAlias(
                reference.TargetLogicalAlias,
                reference.ExpectedTargetKind,
                reference.Type,
                index);

            if (byAlias.Count == 1)
            {
                return Resolved(reference, byAlias[0], MatchConfidence.Logical);
            }

            if (byAlias.Count > 1)
            {
                return Ambiguous(reference, byAlias);
            }

            string placeholder = reference.ExpectedTargetKind is SnapshotItemKind k
                ? $"{k.ToString().ToLowerInvariant()}:alias:{reference.TargetLogicalAlias}"
                : $"alias:{reference.TargetLogicalAlias}";
            return Missing(reference, placeholder, reference.TargetLogicalAlias);
        }

        return new DependencyEdge(
            reference.SourceStableKey,
            $"{reference.Type}:invalid",
            reference.Type,
            reference.Requirement,
            DependencyResolution.Invalid,
            MatchConfidence.None,
            reference.EvidencePath,
            detail: "Reference has neither key nor logical alias.");
    }

    private static IReadOnlyList<SnapshotItem> ResolveByKey(
        Guid key,
        SnapshotItemKind? expectedKind,
        DependencyType type,
        DependencySnapshotIndex index)
    {
        if (expectedKind is not null)
        {
            return index.FindByKey(key, expectedKind);
        }

        if (type == DependencyType.Composition)
        {
            var results = new List<SnapshotItem>();
            results.AddRange(index.FindByKey(key, SnapshotItemKind.DocumentType));
            results.AddRange(index.FindByKey(key, SnapshotItemKind.ElementType));
            return results;
        }

        return index.FindByKey(key, expectedKind: null);
    }

    private static IReadOnlyList<SnapshotItem> ResolveByAlias(
        string alias,
        SnapshotItemKind? expectedKind,
        DependencyType type,
        DependencySnapshotIndex index)
    {
        if (expectedKind is not null)
        {
            return index.FindByLogicalAlias(alias, expectedKind);
        }

        if (type == DependencyType.Composition)
        {
            var results = new List<SnapshotItem>();
            results.AddRange(index.FindByLogicalAlias(alias, SnapshotItemKind.DocumentType));
            results.AddRange(index.FindByLogicalAlias(alias, SnapshotItemKind.ElementType));
            return results;
        }

        return index.FindByLogicalAlias(alias, expectedKind: null);
    }

    private static DependencyEdge Resolved(DependencyReference reference, SnapshotItem target, MatchConfidence confidence)
    {
        DependencyResolution resolution = DependencyResolution.Resolved;
        string detail = reference.Detail ?? string.Empty;

        if (string.Equals(reference.SourceStableKey, target.StableKey, StringComparison.Ordinal))
        {
            // Self-reference: Parent/Template master loops can be valid; Composition self is Invalid.
            if (reference.Type is DependencyType.Composition or DependencyType.DataType)
            {
                resolution = DependencyResolution.Invalid;
                detail = "Self-reference is invalid for this dependency type.";
            }
        }

        return new DependencyEdge(
            reference.SourceStableKey,
            target.StableKey,
            reference.Type,
            reference.Requirement,
            resolution,
            confidence,
            reference.EvidencePath,
            target.DisplayName,
            string.IsNullOrWhiteSpace(detail) ? null : detail);
    }

    private static DependencyEdge Ambiguous(DependencyReference reference, IReadOnlyList<SnapshotItem> candidates)
    {
        string detail = "Multiple candidates: " + string.Join(", ", candidates.Select(c => c.StableKey));
        string toKey = candidates
            .OrderBy(c => (int)c.Kind)
            .ThenBy(c => c.StableKey, StringComparer.Ordinal)
            .First()
            .StableKey;

        return new DependencyEdge(
            reference.SourceStableKey,
            toKey,
            reference.Type,
            reference.Requirement,
            DependencyResolution.Ambiguous,
            MatchConfidence.Ambiguous,
            reference.EvidencePath,
            candidates[0].DisplayName,
            detail);
    }

    private static DependencyEdge Missing(DependencyReference reference, string missingKey, string? displayName) =>
        new(
            reference.SourceStableKey,
            missingKey,
            reference.Type,
            reference.Requirement,
            DependencyResolution.Missing,
            MatchConfidence.None,
            reference.EvidencePath,
            displayName,
            reference.Detail);
}
