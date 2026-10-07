using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Reusable indexes for impact rules (built once per analysis).</summary>
public sealed class ImpactAnalysisContext
{
    public ImpactAnalysisContext(
        EnvironmentComparison comparison,
        DependencyAnalysis dependencyAnalysis,
        ImpactRiskPolicy policy,
        bool targetHasActiveDrift = false)
    {
        Comparison = Ensure.NotNull(comparison, nameof(comparison));
        DependencyAnalysis = Ensure.NotNull(dependencyAnalysis, nameof(dependencyAnalysis));
        Policy = Ensure.NotNull(policy, nameof(policy));
        TargetHasActiveDrift = targetHasActiveDrift;
        ProjectedChangeSet = new ProjectedChangeSet(comparison);
        SourceGraph = new DependencyGraph(dependencyAnalysis.Nodes, dependencyAnalysis.Edges);

        DifferencesByStableKey = comparison.Differences
            .GroupBy(d => d.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        MissingByRequiredBy = dependencyAnalysis.MissingDependencies
            .GroupBy(m => m.RequiredByStableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<MissingDependency>)g.ToArray(), StringComparer.Ordinal);

        // Prefer target identity for reverse lookup on Removed items; also index source graph dependents.
        DependentsCache = new Dictionary<string, DependencyTraversal.TraversalResult>(StringComparer.Ordinal);
    }

    public EnvironmentComparison Comparison { get; }
    public DependencyAnalysis DependencyAnalysis { get; }
    public ImpactRiskPolicy Policy { get; }
    public ProjectedChangeSet ProjectedChangeSet { get; }
    public DependencyGraph SourceGraph { get; }
    public bool TargetHasActiveDrift { get; }
    public IReadOnlyDictionary<string, EnvironmentDifference> DifferencesByStableKey { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<MissingDependency>> MissingByRequiredBy { get; }
    private Dictionary<string, DependencyTraversal.TraversalResult> DependentsCache { get; }

    public DependencyTraversal.TraversalResult GetDependents(string stableKey)
    {
        if (DependentsCache.TryGetValue(stableKey, out DependencyTraversal.TraversalResult? cached))
        {
            return cached;
        }

        DependencyTraversal.TraversalResult result = DependencyTraversal.Reverse(
            SourceGraph,
            stableKey,
            Policy.MaxTraversalDepth,
            Policy.MaxDependentsReturned);
        DependentsCache[stableKey] = result;
        return result;
    }

    /// <summary>
    /// Reverse dependents for a difference, including alternate composition identities.
    /// Composition link items use <c>composition:{owner}:{key}</c> while edges target
    /// <c>elementtype:{key}</c> / <c>documenttype:{key}</c>.
    /// </summary>
    public DependencyTraversal.TraversalResult GetDependentsForDifference(EnvironmentDifference difference)
    {
        string rootKey = difference.Target?.StableKey
            ?? difference.Source?.StableKey
            ?? difference.StableKey;

        var candidateKeys = new List<string> { rootKey };
        foreach (string alt in CompositionLookupKeys(difference))
        {
            if (!candidateKeys.Contains(alt, StringComparer.Ordinal))
            {
                candidateKeys.Add(alt);
            }
        }

        var direct = new HashSet<string>(StringComparer.Ordinal);
        var transitive = new HashSet<string>(StringComparer.Ordinal);
        var cycles = new List<DependencyCycle>();
        bool truncated = false;

        foreach (string key in candidateKeys.OrderBy(k => k, StringComparer.Ordinal))
        {
            DependencyTraversal.TraversalResult part = GetDependents(key);
            foreach (string d in part.Direct)
            {
                direct.Add(d);
            }

            foreach (string t in part.Transitive)
            {
                transitive.Add(t);
            }

            cycles.AddRange(part.CyclesEncountered);
            truncated |= part.Truncated;
        }

        return new DependencyTraversal.TraversalResult(
            direct.OrderBy(s => s, StringComparer.Ordinal).Take(Policy.MaxDependentsReturned).ToArray(),
            transitive.OrderBy(s => s, StringComparer.Ordinal).Take(Policy.MaxDependentsReturned).ToArray(),
            truncated,
            cycles
                .GroupBy(c => string.Join("|", c.Path), StringComparer.Ordinal)
                .Select(g => g.First())
                .Take(8)
                .ToArray());
    }

    public IReadOnlyList<MissingDependency> GetMissingFor(string stableKey) =>
        MissingByRequiredBy.TryGetValue(stableKey, out IReadOnlyList<MissingDependency>? list)
            ? list
            : Array.Empty<MissingDependency>();

    private static IEnumerable<string> CompositionLookupKeys(EnvironmentDifference difference)
    {
        SnapshotItem? item = difference.Target ?? difference.Source;
        if (item is null)
        {
            yield break;
        }

        if (item.Kind == SnapshotItemKind.Composition)
        {
            Guid? compositionKey = TryReadGuidProperty(item.CanonicalData, "compositionKey");
            if (compositionKey is Guid key)
            {
                yield return SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, key);
                yield return SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key);
            }
            else if (TryParseTrailingGuid(item.StableKey, out Guid fromStable))
            {
                yield return SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, fromStable);
                yield return SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, fromStable);
            }
        }
        else if (item.Kind is SnapshotItemKind.ElementType or SnapshotItemKind.DocumentType
                 && TryParseTrailingGuid(item.StableKey, out Guid typeKey))
        {
            // Cross-kind fallback: composition targets may resolve as either kind.
            yield return SnapshotItemFactory.BuildKeyIdentity(
                item.Kind == SnapshotItemKind.ElementType
                    ? SnapshotItemKind.DocumentType
                    : SnapshotItemKind.ElementType,
                typeKey);
        }
    }

    private static Guid? TryReadGuidProperty(string canonicalJson, string propertyName)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(canonicalJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty(propertyName, out JsonElement prop)
                && prop.ValueKind == JsonValueKind.String
                && Guid.TryParse(prop.GetString(), out Guid value))
            {
                return value;
            }
        }
        catch (JsonException)
        {
            // ignore malformed payload
        }

        return null;
    }

    private static bool TryParseTrailingGuid(string stableKey, out Guid key)
    {
        key = default;
        int lastColon = stableKey.LastIndexOf(':');
        string candidate = lastColon >= 0 ? stableKey[(lastColon + 1)..] : stableKey;
        return Guid.TryParse(candidate, out key);
    }
}
