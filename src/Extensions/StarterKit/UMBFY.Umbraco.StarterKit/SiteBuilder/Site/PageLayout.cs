using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Site;

/// <summary>
/// The width and chrome of one page (SK-08.4.7), chosen on its Layout tab. A fixed list: the stored
/// dropdown label maps to a value, anything else is <see cref="Default"/>. Not inherited by sub pages.
/// </summary>
public sealed record PageLayout(string Value, string Label)
{
    public static readonly PageLayout Default = new("default", "Default");
    public static readonly PageLayout Narrow = new("narrow", "Narrow (reading width)");
    public static readonly PageLayout Wide = new("wide", "Wide");
    public static readonly PageLayout Full = new("full", "Full width");
    public static readonly PageLayout Landing = new("landing", "Landing page (full width, no breadcrumbs)");

    /// <summary>Every layout, in the order the editor sees them.</summary>
    public static IReadOnlyList<PageLayout> All { get; } = [Default, Narrow, Wide, Full, Landing];

    /// <summary>The dropdown labels (stored values of the data type).</summary>
    public static IReadOnlyList<string> Labels { get; } = All.Select(l => l.Label).ToArray();

    /// <summary>Class for <c>&lt;main&gt;</c>; null for <see cref="Default"/> so existing pages render unchanged.</summary>
    public string? CssClass => Value == Default.Value ? null : "umbfy-layout--" + Value;

    /// <summary>The breadcrumb bar is left out.</summary>
    public bool HidesBreadcrumbs => Value == Landing.Value;

    /// <summary>A stored label (or value) to a layout; unknown or empty is <see cref="Default"/>.</summary>
    public static PageLayout Parse(string? stored)
    {
        string? text = stored?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return Default;
        }

        return All.FirstOrDefault(l =>
                   string.Equals(l.Label, text, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(l.Value, text, StringComparison.OrdinalIgnoreCase))
               ?? Default;
    }

    /// <summary>The layout chosen on <paramref name="page"/> itself.</summary>
    public static PageLayout For(IPublishedContent page) =>
        Parse(PublishedValues.Text(page, SiteBuilderAliases.PageLayout));
}
