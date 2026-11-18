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
    bool IsAncestorActive,
    string? Description = null,
    bool Mega = false,
    bool SplitStart = false,
    bool Heading = false,
    ResolvedMegaPanel? MegaPanel = null,
    bool Dock = false,
    string? DockLabel = null)
{
    /// <summary>A link, a label that only opens a dropdown, or a category heading inside one.</summary>
    public bool CanRender => !string.IsNullOrWhiteSpace(Label) && (Heading || Link.CanRender || Children.Any(c => c.CanRender));

    public bool HasLink => Link.CanRender;
}

/// <summary>Validated mega menu options; <see cref="Featured"/> is null without a title or link.</summary>
public sealed record ResolvedMegaPanel(int? Columns, bool FullWidth, ResolvedMegaFeature? Featured)
{
    public bool IsDefault => Columns is null && !FullWidth && Featured is null;
}

public sealed record ResolvedMegaFeature(string? Title, string? Text, Site.UmbfyMenuImage? Image, UmbfyLink? Link);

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
        bool hasChildren = item.Children is { Count: > 0 };
        if (item.Heading && depth > 0)
        {
            // A category heading inside a dropdown or mega menu: a label, never a link.
            return new ResolvedNavigationItem(item.Label.Trim(), new UmbfyLink(UmbfyLinkKind.Anchor, item.Label.Trim(), null, IsResolved: false), [], null, false, false, Heading: true);
        }

        if (!link.CanRender && !hasChildren)
        {
            diagnostics.Add("nav-unresolved:" + item.Label);
            return null;
        }

        string pathKey = (link.CanRender ? link.Href : "#" + depth) + "|" + item.Label;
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
        if (!link.CanRender && children.Count == 0)
        {
            diagnostics.Add("nav-unresolved:" + item.Label);
            return null;
        }

        return new ResolvedNavigationItem(
            item.Label.Trim(),
            link,
            children,
            string.IsNullOrWhiteSpace(item.Icon) ? null : item.Icon.Trim(),
            isActive,
            ancestor,
            string.IsNullOrWhiteSpace(item.Description) ? null : item.Description.Trim(),
            item.Mega && children.Count > 0,
            MegaPanel: item.Mega && children.Count > 0 && depth == 0 ? ResolveMegaPanel(item.MegaPanel) : null,
            Dock: item.Dock,
            DockLabel: string.IsNullOrWhiteSpace(item.DockLabel) ? null : item.DockLabel.Trim());
    }

    private ResolvedMegaPanel? ResolveMegaPanel(Site.MegaPanelInput? input)
    {
        if (input is null)
        {
            return null;
        }

        int? columns = input.Columns is >= 2 and <= 4 ? input.Columns : null;
        UmbfyLink? link = input.FeaturedLink is { } l ? _links.Resolve(l) : null;
        if (link is { CanRender: false })
        {
            link = null;
        }

        string? title = string.IsNullOrWhiteSpace(input.FeaturedTitle) ? null : input.FeaturedTitle.Trim();
        string? text = string.IsNullOrWhiteSpace(input.FeaturedText) ? null : input.FeaturedText.Trim();
        ResolvedMegaFeature? featured = title is null && link is null
            ? null
            : new ResolvedMegaFeature(title, text, input.FeaturedImage, link);
        ResolvedMegaPanel panel = new(columns, input.FullWidth, featured);
        return panel.IsDefault ? null : panel;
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
