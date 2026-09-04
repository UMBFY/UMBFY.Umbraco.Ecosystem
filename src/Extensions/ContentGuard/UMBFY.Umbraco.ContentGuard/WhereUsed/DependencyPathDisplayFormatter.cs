using System.Text;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

/// <summary>
/// Formats an immutable CG-01 dependency path for editor display without mutating the domain path.
/// </summary>
public static partial class DependencyPathDisplayFormatter
{
    [GeneratedRegex(@"^(?<alias>[^\[]+)\[(?<index>\d+)\]$", RegexOptions.CultureInvariant)]
    private static partial Regex IndexedSegmentRegex();

    /// <summary>
    /// Legacy/simple format used by tests and callers without property context.
    /// Never emits raw <c>item (0)</c>-style fragments for collection segments.
    /// </summary>
    public static string Format(string? path) =>
        Format(path, propertyAlias: null, includeCollectionOrdinals: null);

    /// <summary>
    /// Editor-facing path/reference label.
    /// When <paramref name="includeCollectionOrdinals"/> is false, lone collection indices
    /// (typical single-value Multi URL / picker entries) are omitted.
    /// When true, collection indices render as friendly 1-based ordinals (Link 1, Link 2).
    /// </summary>
    public static string Format(
        string? path,
        string? propertyAlias,
        bool? includeCollectionOrdinals)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return string.Empty;

        var start = 0;
        if (!string.IsNullOrWhiteSpace(propertyAlias)
            && string.Equals(StripIndex(parts[0]), propertyAlias, StringComparison.OrdinalIgnoreCase))
        {
            start = 1;
        }

        var inferredMulti = includeCollectionOrdinals
            ?? InferMultiFromPath(parts);

        var sb = new StringBuilder();
        for (var i = start; i < parts.Length; i++)
        {
            var label = FormatSegment(parts[i], inferredMulti);
            if (string.IsNullOrEmpty(label))
                continue;

            if (sb.Length > 0)
                sb.Append(" → ");
            sb.Append(label);
        }

        return sb.ToString();
    }

    /// <summary>
    /// Returns true when edges for the same source/property include more than one collection slot.
    /// </summary>
    public static bool IsMultiValueCollection(
        IEnumerable<string?> pathsForSameProperty)
    {
        var indices = new HashSet<int>();
        foreach (var path in pathsForSameProperty)
        {
            if (string.IsNullOrWhiteSpace(path))
                continue;

            foreach (var part in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (TryParseIndexed(part, out var alias, out var index)
                    && IsCollectionAlias(alias))
                {
                    indices.Add(index);
                }
            }
        }

        return indices.Count > 1;
    }

    public static int? TryGetPrimaryCollectionIndex(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;

        foreach (var part in path.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (TryParseIndexed(part, out var alias, out var index) && IsCollectionAlias(alias))
                return index;
        }

        return null;
    }

    private static bool InferMultiFromPath(string[] parts)
    {
        var indices = new HashSet<int>();
        foreach (var part in parts)
        {
            if (TryParseIndexed(part, out var alias, out var index) && IsCollectionAlias(alias))
                indices.Add(index);
        }

        return indices.Count > 1 || indices.Any(i => i > 0);
    }

    private static string FormatSegment(string part, bool includeCollectionOrdinals)
    {
        if (!TryParseIndexed(part, out var alias, out var index))
            return part;

        if (IsCollectionAlias(alias))
        {
            if (!includeCollectionOrdinals)
                return string.Empty;

            return $"Link {index + 1}";
        }

        // Nested block/grid indices: friendly 1-based ordinal without raw parentheses.
        return $"{alias} {index + 1}";
    }

    private static bool IsCollectionAlias(string alias) =>
        string.Equals(alias, "item", StringComparison.OrdinalIgnoreCase)
        || string.Equals(alias, "items", StringComparison.OrdinalIgnoreCase);

    private static string StripIndex(string part) =>
        TryParseIndexed(part, out var alias, out _) ? alias : part;

    private static bool TryParseIndexed(string part, out string alias, out int index)
    {
        alias = part;
        index = 0;
        var match = IndexedSegmentRegex().Match(part);
        if (!match.Success)
            return false;

        alias = match.Groups["alias"].Value;
        return int.TryParse(match.Groups["index"].Value, out index);
    }
}
