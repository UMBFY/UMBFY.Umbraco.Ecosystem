namespace UMBFY.Umbraco.MediaOrder.Authorization;

/// <summary>
/// The part of the media tree a backoffice user may see, as Umbraco node paths. Applied in SQL so totals, aggregates and
/// paging match what the user can open (instead of filtering a page after the fact).
/// </summary>
public sealed class MediaAccessScope
{
    private MediaAccessScope(bool unrestricted, IReadOnlyList<string> startNodePaths)
    {
        Unrestricted = unrestricted;
        StartNodePaths = startNodePaths;
    }

    /// <summary>Root access: every (non-trashed) item is visible.</summary>
    public static MediaAccessScope All { get; } = new(true, []);

    /// <summary>No media access at all.</summary>
    public static MediaAccessScope None { get; } = new(false, []);

    /// <summary>True when the user has media root access.</summary>
    public bool Unrestricted { get; }

    /// <summary>Paths of the user's media start nodes (each node and its descendants are visible).</summary>
    public IReadOnlyList<string> StartNodePaths { get; }

    /// <summary>True when nothing is visible.</summary>
    public bool IsEmpty => !Unrestricted && StartNodePaths.Count == 0;

    public static MediaAccessScope FromStartNodePaths(IEnumerable<string>? paths)
    {
        string[] cleaned = (paths ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().TrimEnd(','))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (cleaned.Any(p => p == "-1"))
            return All;

        // A start node nested under another start node adds nothing; keep the outermost paths only.
        string[] outermost = cleaned
            .Where(p => !cleaned.Any(other => other != p && p.StartsWith(other + ",", StringComparison.Ordinal)))
            .ToArray();

        return outermost.Length == 0 ? None : new MediaAccessScope(false, outermost);
    }

    /// <summary>True when a node with this path is inside the scope (and not in the recycle bin).</summary>
    public bool Contains(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || IsTrashed(path))
            return false;

        return Unrestricted
               || StartNodePaths.Any(p => path == p || path.StartsWith(p + ",", StringComparison.Ordinal));
    }

    public static bool IsTrashed(string? path) =>
        path is not null
        && (path == "-1,-21" || path.StartsWith(Persistence.MediaOrderPersistenceConstants.RecycleBinPathPrefix, StringComparison.Ordinal));
}
