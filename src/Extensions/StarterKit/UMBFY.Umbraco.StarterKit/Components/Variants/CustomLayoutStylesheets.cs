using Microsoft.AspNetCore.Http;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// 0.104 (#438): the stylesheets registered layouts brought with them, and which of them a page needs. The set is
/// published once at start-up from the layouts that were accepted, so a layout the rules refused — or one whose id
/// a packaged component already uses — contributes nothing here either.
/// </summary>
public interface ICustomLayoutStylesheets
{
    /// <summary>True when no registered layout brought a stylesheet, so a page need not look.</summary>
    bool IsEmpty { get; }

    /// <summary>
    /// The stylesheets the given layouts need: one entry per file however many layouts or blocks ask for it,
    /// ordered by layout id so the same page always links them in the same order.
    /// </summary>
    IReadOnlyList<string> Hrefs(IEnumerable<string> layoutIds);
}

/// <inheritdoc />
public sealed class CustomLayoutStylesheets : ICustomLayoutStylesheets
{
    private IReadOnlyDictionary<string, string> _byLayout = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <inheritdoc />
    public bool IsEmpty => _byLayout.Count == 0;

    /// <summary>Records the accepted layouts' stylesheets. Called once, at start-up, before any page is rendered.</summary>
    public void Publish(IEnumerable<CustomComponentVariant> accepted)
    {
        ArgumentNullException.ThrowIfNull(accepted);
        Dictionary<string, string> map = new(StringComparer.Ordinal);
        foreach (CustomComponentVariant variant in accepted)
        {
            if (variant.Stylesheet is { Length: > 0 } sheet && CustomComponentVariantRules.RejectStylesheet(variant.Id, sheet) is null)
            {
                map[variant.Id] = sheet.Trim();
            }
        }

        _byLayout = map;
    }

    /// <inheritdoc />
    public IReadOnlyList<string> Hrefs(IEnumerable<string> layoutIds)
    {
        ArgumentNullException.ThrowIfNull(layoutIds);
        if (_byLayout.Count == 0)
        {
            return [];
        }

        return [.. layoutIds
            .Where(id => id is { Length: > 0 })
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .Select(id => _byLayout.TryGetValue(id, out string? href) ? href : null)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)];
    }
}

/// <summary>
/// 0.104 (#438): which registered layouts a page actually rendered. The renderer notes each one as it renders it;
/// the head reads the set afterwards (a view's body runs before its layout), so a layout's stylesheet is linked on
/// the pages that use it and nowhere else.
/// </summary>
public static class RenderedCustomLayouts
{
    private const string ItemKey = "umbfy-custom-layouts";

    /// <summary>Notes that this request rendered the given layout.</summary>
    public static void Record(HttpContext? context, string? layoutId)
    {
        if (context is null || layoutId is not { Length: > 0 } || !layoutId.Contains('.', StringComparison.Ordinal))
        {
            return;
        }

        if (context.Items.TryGetValue(ItemKey, out object? existing) && existing is HashSet<string> set)
        {
            set.Add(layoutId);
            return;
        }

        context.Items[ItemKey] = new HashSet<string>(StringComparer.Ordinal) { layoutId };
    }

    /// <summary>The registered layouts this request has rendered so far.</summary>
    public static IReadOnlyCollection<string> Used(HttpContext? context) =>
        context is not null && context.Items.TryGetValue(ItemKey, out object? existing) && existing is HashSet<string> set
            ? set
            : [];
}
