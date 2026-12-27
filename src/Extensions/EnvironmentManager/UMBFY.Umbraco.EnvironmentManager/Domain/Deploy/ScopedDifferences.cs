using System.Globalization;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Deploy;

/// <summary>What to show of a comparison when only some content and media is deployed.</summary>
public static partial class ScopedDifferences
{
    /// <summary>
    /// The picked content, and the differences in schema it cannot do without. The items above it only show when the
    /// target does not have them.
    /// </summary>
    public static EnvironmentDifference[] Select(IReadOnlyList<EnvironmentDifference> differences, DependencyGraph source)
    {
        EnvironmentDifference[] content = differences.Where(d => IsContent(d.Kind) && !IsOnlyContext(d)).ToArray();
        var needed = new HashSet<string>(StringComparer.Ordinal);
        var queue = new Queue<string>(content.Where(d => d.Source is not null).Select(d => d.Source!.StableKey));
        Dictionary<string, SnapshotItem> dataTypes = differences
            .Where(d => d is { Kind: SnapshotItemKind.DataType, Source: not null })
            .ToDictionary(d => d.Source!.StableKey, d => d.Source!, StringComparer.Ordinal);
        while (queue.TryDequeue(out string? key))
        {
            IEnumerable<string> next = source.GetDependencies(key).Select(edge => edge.ToStableKey);
            if (dataTypes.TryGetValue(key, out SnapshotItem? dataType))
            {
                next = next.Concat(BlocksOf(dataType));
            }

            foreach (string dependency in next.Where(needed.Add))
            {
                queue.Enqueue(dependency);
            }
        }

        // A schema item that exists on the target only is never something the content needs.
        return content
            .Concat(differences.Where(d => !IsContent(d.Kind) && d.Source is not null && needed.Contains(d.Source.StableKey) && !IsOnlyAboutChildren(d)))
            .ToArray();
    }

    /// <param name="differences">Of the preview.</param>
    /// <param name="lastDeployed">Fingerprints the last deployments left on the target, by stable key.</param>
    /// <param name="targetName">As the person knows it.</param>
    public static IReadOnlyDictionary<string, string> Warn(
        IEnumerable<EnvironmentDifference> differences,
        IReadOnlyDictionary<string, string> lastDeployed,
        string targetName)
    {
        var warnings = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (EnvironmentDifference difference in differences.Where(d => IsContent(d.Kind) && d.Target is not null))
        {
            SnapshotItem target = difference.Target!;
            if (target.Attributes.ContainsKey(ContentAttributes.PendingEdits))
            {
                warnings[difference.StableKey] = $"Someone has edits on {targetName} that are not published yet. They will be lost.";
            }
            else if (lastDeployed.TryGetValue(target.StableKey, out string? left))
            {
                if (!string.Equals(left, target.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    warnings[difference.StableKey] = $"Edited on {targetName} since it was last deployed there.";
                }
            }
            else if (difference.Source is not null && Updated(target) > Updated(difference.Source))
            {
                warnings[difference.StableKey] = $"Edited more recently on {targetName}.";
            }
        }

        return warnings;
    }

    /// <summary>Keys of all documents or all media in a snapshot.</summary>
    public static Guid[] KeysOf(EnvironmentSnapshot snapshot, SnapshotItemKind kind) =>
        snapshot.Items.Where(i => i.Kind == kind).Select(i => ContentPayload.Parse(i.CanonicalData).Key).ToArray();

    public static bool IsContent(SnapshotItemKind kind) => kind is SnapshotItemKind.Content or SnapshotItemKind.Media;

    /// <summary>
    /// The element types a block editor offers. Not in the dependency graph, because blocks within blocks make a circle,
    /// which a plan refuses; a data type can be saved before its blocks exist.
    /// </summary>
    private static IEnumerable<string> BlocksOf(SnapshotItem dataType) =>
        BlockKey().Matches(dataType.CanonicalData)
            .Select(m => SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, Guid.Parse(m.Groups[1].Value)));

    /// <summary>Which types are allowed below it. Says nothing about the picked content, and those types may not be there.</summary>
    private static bool IsOnlyAboutChildren(EnvironmentDifference difference) =>
        difference is { State: DifferenceState.Modified, FieldDifferences.Count: > 0 }
        && difference.FieldDifferences.All(f => f.Path.StartsWith("allowedContentTypes", StringComparison.Ordinal));

    [GeneratedRegex("\"(?:content|settings)ElementTypeKey\":\"([0-9a-fA-F-]{36})\"")]
    private static partial Regex BlockKey();

    private static bool IsOnlyContext(EnvironmentDifference difference) => difference.Source is null
        ? difference.Target!.Attributes.ContainsKey(ContentAttributes.Context)
        : difference.Target is not null && difference.Source.Attributes.ContainsKey(ContentAttributes.Context);

    private static DateTimeOffset Updated(SnapshotItem item) =>
        item.Attributes.TryGetValue(ContentAttributes.Updated, out string? text)
        && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset at)
            ? at
            : DateTimeOffset.MinValue;
}
