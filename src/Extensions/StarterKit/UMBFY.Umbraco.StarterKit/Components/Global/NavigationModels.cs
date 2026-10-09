using UMBFY.Umbraco.StarterKit.Components.Links;

namespace UMBFY.Umbraco.StarterKit.Components.Global;

/// <summary>
/// Validated navigation tree for rendering (Header / mobile / footer).
/// </summary>
public sealed record ResolvedNavigationItem(
    string Label,
    UmbfyLink Link,
    IReadOnlyList<ResolvedNavigationItem> Children,
    string? Icon,
    bool IsActive,
    bool IsAncestorActive)
{
    public bool CanRender => Link.CanRender && !string.IsNullOrWhiteSpace(Label);
}

public sealed record ResolvedNavigation(
    IReadOnlyList<ResolvedNavigationItem> Items,
    string DisplayVariant,
    int MaxDepth,
    IReadOnlyList<string> Diagnostics)
{
    public static ResolvedNavigation Empty { get; } =
        new([], "horizontal", 3, Array.Empty<string>());
}

public interface INavigationResolver
{
    ResolvedNavigation Resolve(
        IEnumerable<Site.NavigationItem>? items,
        string? currentPath = null,
        string displayVariant = "horizontal",
        int maxDepth = 3);
}

public sealed class NavigationResolver : INavigationResolver
{
    private const int AbsoluteMaxDepth = 6;
    private readonly IUmbfyLinkResolver _links;

    public NavigationResolver(IUmbfyLinkResolver links)
    {
        _links = links;
    }

    public ResolvedNavigation Resolve(
        IEnumerable<Site.NavigationItem>? items,
        string? currentPath = null,
        string displayVariant = "horizontal",
        int maxDepth = 3)
    {
        if (items is null)
        {
            return ResolvedNavigation.Empty;
        }

        int depthLimit = Math.Clamp(maxDepth, 1, AbsoluteMaxDepth);
        List<string> diagnostics = [];
        HashSet<string> seenPaths = new(StringComparer.OrdinalIgnoreCase);
        List<ResolvedNavigationItem> roots = [];

        foreach (Site.NavigationItem item in items.Where(i => i.Visible).OrderBy(i => i.SortOrder))
        {
            ResolvedNavigationItem? resolved = ResolveItem(item, currentPath, depth: 0, depthLimit, seenPaths, diagnostics);
            if (resolved is not null)
            {
                roots.Add(resolved);
            }
        }

        string variant = displayVariant.ToLowerInvariant() switch
        {
            "dropdown" => "dropdown",
            "vertical" => "vertical",
            "mobile" => "mobile",
            "mega" => "mega",
            _ => "horizontal",
        };

        return new ResolvedNavigation(roots, variant, depthLimit, diagnostics);
    }

    private ResolvedNavigationItem? ResolveItem(
        Site.NavigationItem item,
        string? currentPath,
        int depth,
        int maxDepth,
        HashSet<string> seenPaths,
        List<string> diagnostics)
    {
        if (depth >= maxDepth)
        {
            diagnostics.Add("nav-depth-truncated:" + item.Label);
            return null;
        }

        if (string.IsNullOrWhiteSpace(item.Label))
        {
            diagnostics.Add("nav-empty-label");
            return null;
        }

        UmbfyLink link = _links.Resolve(item.Link with { Label = item.Label });
        if (!link.CanRender)
        {
            diagnostics.Add("nav-unresolved:" + item.Label);
            return null;
        }

        string pathKey = (link.Href ?? string.Empty) + "|" + item.Label;
        if (!seenPaths.Add(pathKey))
        {
            diagnostics.Add("nav-circular-or-duplicate:" + item.Label);
            return null;
        }

        bool isActive = IsActive(link.Href, currentPath);
        List<ResolvedNavigationItem> children = [];
        if (item.Children is { Count: > 0 })
        {
            foreach (Site.NavigationItem child in item.Children.Where(c => c.Visible).OrderBy(c => c.SortOrder))
            {
                ResolvedNavigationItem? resolvedChild = ResolveItem(child, currentPath, depth + 1, maxDepth, seenPaths, diagnostics);
                if (resolvedChild is not null)
                {
                    children.Add(resolvedChild);
                }
            }
        }

        bool ancestor = children.Any(c => c.IsActive || c.IsAncestorActive);
        seenPaths.Remove(pathKey);
        return new ResolvedNavigationItem(
            item.Label.Trim(),
            link,
            children,
            string.IsNullOrWhiteSpace(item.Icon) ? null : item.Icon.Trim(),
            isActive,
            ancestor);
    }

    private static bool IsActive(string? href, string? currentPath)
    {
        if (string.IsNullOrWhiteSpace(href) || string.IsNullOrWhiteSpace(currentPath))
        {
            return false;
        }

        string a = href.TrimEnd('/');
        string b = currentPath.TrimEnd('/');
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
