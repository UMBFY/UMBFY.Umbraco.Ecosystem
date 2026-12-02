using Umbraco.Cms.Core;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

/// <summary>
/// The part of the content tree a backoffice user may browse, as Umbraco node paths.
/// Mirrors Media Order's scope model so inventory filtering cannot leak restricted subtrees.
/// </summary>
public sealed class ContentAccessScope
{
    private ContentAccessScope(bool unrestricted, IReadOnlyList<string> startNodePaths)
    {
        Unrestricted = unrestricted;
        StartNodePaths = startNodePaths;
    }

    public static ContentAccessScope All { get; } = new(true, []);

    public static ContentAccessScope None { get; } = new(false, []);

    public bool Unrestricted { get; }

    public IReadOnlyList<string> StartNodePaths { get; }

    public bool IsEmpty => !Unrestricted && StartNodePaths.Count == 0;

    public static ContentAccessScope FromStartNodePaths(IEnumerable<string>? paths)
    {
        string[] cleaned = (paths ?? [])
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p.Trim().TrimEnd(','))
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        if (cleaned.Any(p => p == Constants.System.RootString || p == Constants.System.Root.ToString()))
        {
            return All;
        }

        string[] outermost = cleaned
            .Where(p => !cleaned.Any(other => other != p && p.StartsWith(other + ",", StringComparison.Ordinal)))
            .ToArray();

        return outermost.Length == 0 ? None : new ContentAccessScope(false, outermost);
    }

    public bool Contains(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || IsTrashed(path))
        {
            return false;
        }

        return Unrestricted
               || StartNodePaths.Any(p => path == p || path.StartsWith(p + ",", StringComparison.Ordinal));
    }

    public static bool IsTrashed(string? path) =>
        path is not null
        && (path == Constants.System.RecycleBinContentString
            || path.StartsWith(Constants.System.RecycleBinContentPathPrefix, StringComparison.Ordinal));
}
