using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>
/// Pure projected target state after applying selected plan changes.
/// Analysis only — never mutates snapshots or Umbraco.
/// </summary>
public sealed class ProjectedPlanState
{
    private readonly HashSet<string> _presentStableKeys;
    private readonly HashSet<string> _removedStableKeys;
    private readonly Dictionary<string, string> _expectedFingerprints;

    public ProjectedPlanState(EnvironmentComparison comparison, IEnumerable<string> selectedStableKeys)
    {
        _presentStableKeys = new HashSet<string>(StringComparer.Ordinal);
        _removedStableKeys = new HashSet<string>(StringComparer.Ordinal);
        _expectedFingerprints = new Dictionary<string, string>(StringComparer.Ordinal);

        var selected = new HashSet<string>(selectedStableKeys, StringComparer.Ordinal);

        // Start from target presence
        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            if (difference.Target is not null)
            {
                _presentStableKeys.Add(difference.Target.StableKey);
                _expectedFingerprints[difference.Target.StableKey] = difference.Target.Fingerprint;
            }
        }

        // Apply selected mutations conceptually
        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            if (!selected.Contains(difference.StableKey))
            {
                continue;
            }

            switch (difference.State)
            {
                case DifferenceState.Added when difference.Source is not null:
                    _presentStableKeys.Add(difference.Source.StableKey);
                    _expectedFingerprints[difference.Source.StableKey] = difference.Source.Fingerprint;
                    _removedStableKeys.Remove(difference.Source.StableKey);
                    break;
                case DifferenceState.Modified when difference.Source is not null:
                {
                    string key = difference.Target?.StableKey ?? difference.Source.StableKey;
                    _presentStableKeys.Add(key);
                    _expectedFingerprints[key] = difference.Source.Fingerprint;
                    break;
                }
                case DifferenceState.Removed when difference.Target is not null:
                    _presentStableKeys.Remove(difference.Target.StableKey);
                    _removedStableKeys.Add(difference.Target.StableKey);
                    _expectedFingerprints.Remove(difference.Target.StableKey);
                    break;
            }
        }

        // Unchanged items on target remain present with original fingerprints
        foreach (EnvironmentDifference difference in comparison.Differences.Where(d => d.State == DifferenceState.Unchanged && d.Target is not null))
        {
            _presentStableKeys.Add(difference.Target!.StableKey);
            _expectedFingerprints[difference.Target.StableKey] = difference.Target.Fingerprint;
        }
    }

    public bool IsPresent(string stableKey) => _presentStableKeys.Contains(stableKey);

    public bool IsRemoved(string stableKey) => _removedStableKeys.Contains(stableKey);

    public bool TryGetExpectedFingerprint(string stableKey, out string? fingerprint) =>
        _expectedFingerprints.TryGetValue(stableKey, out fingerprint);

    /// <summary>Lightweight descriptor for ENV-10 — not a full ENV-02 snapshot fingerprint.</summary>
    public string Descriptor()
    {
        IEnumerable<string> lines = _expectedFingerprints
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Key + "=" + kv.Value);
        string material = "projected-v1\n" + string.Join('\n', lines) + "\nremoved:" +
                          string.Join(',', _removedStableKeys.OrderBy(s => s, StringComparer.Ordinal));
        return SnapshotFingerprint.Sha256Hex(material);
    }
}
