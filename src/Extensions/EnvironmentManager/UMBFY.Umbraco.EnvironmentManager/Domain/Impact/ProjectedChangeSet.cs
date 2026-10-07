using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Lightweight immutable view of the intended change set for accompanying-dependency reasoning.
/// Does not mutate snapshots or call Umbraco.
/// </summary>
public sealed class ProjectedChangeSet
{
    private readonly HashSet<string> _addedStableKeys;
    private readonly HashSet<string> _addedLogicalAliases;
    private readonly HashSet<string> _removedStableKeys;

    public ProjectedChangeSet(EnvironmentComparison comparison)
    {
        _addedStableKeys = new HashSet<string>(StringComparer.Ordinal);
        _addedLogicalAliases = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _removedStableKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            if (difference.State == DifferenceState.Added && difference.Source is not null)
            {
                _addedStableKeys.Add(difference.Source.StableKey);
                if (!string.IsNullOrWhiteSpace(difference.Source.LogicalAlias))
                {
                    _addedLogicalAliases.Add($"{difference.Source.Kind}:{difference.Source.LogicalAlias}");
                    _addedLogicalAliases.Add(difference.Source.LogicalAlias);
                }
            }
            else if (difference.State == DifferenceState.Removed && difference.Target is not null)
            {
                _removedStableKeys.Add(difference.Target.StableKey);
            }
        }
    }

    public bool IsAddedInChangeSet(string stableKey) =>
        _addedStableKeys.Contains(stableKey);

    public bool IsRemovedInChangeSet(string stableKey) =>
        _removedStableKeys.Contains(stableKey);

    public bool SuppliesDependency(string missingStableKey, string? logicalIdentity, SnapshotItemKind? kind)
    {
        if (_addedStableKeys.Contains(missingStableKey))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(logicalIdentity))
        {
            if (_addedLogicalAliases.Contains(logicalIdentity))
            {
                return true;
            }

            if (kind is not null && _addedLogicalAliases.Contains($"{kind}:{logicalIdentity}"))
            {
                return true;
            }
        }

        // Placeholder keys like documenttype:alias:seo or alias:seo
        const string aliasPrefix = "alias:";
        int idx = missingStableKey.IndexOf(aliasPrefix, StringComparison.Ordinal);
        if (idx >= 0)
        {
            string alias = missingStableKey[(idx + aliasPrefix.Length)..];
            if (_addedLogicalAliases.Contains(alias))
            {
                return true;
            }
        }

        return false;
    }
}
