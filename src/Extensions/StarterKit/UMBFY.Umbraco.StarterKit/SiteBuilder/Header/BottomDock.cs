using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>One link in the bottom dock.</summary>
public sealed record DockEntry(string Label, UmbfyLink Link, string Icon, bool Current, bool InSection);

/// <summary>
/// Bottom dock (0.95): a bar fixed to the bottom of the screen, switched on in the header's Header Design. It is not a
/// second menu: its entries come from the header's main navigation (the entries ticked "Show in Bottom Dock", else the
/// first top-level links), and its Menu entry opens the header's own phone menu (<c>#umbfy-mobile-nav</c>).
/// </summary>
public static class BottomDock
{
    public const int DefaultItems = 4;

    /// <summary>
    /// The dock's links: every entry (at any depth) ticked Show in Bottom Dock, in menu order; when none is ticked,
    /// the top-level entries that have a link. At most <paramref name="max"/>.
    /// </summary>
    public static IReadOnlyList<DockEntry> Entries(ResolvedNavigation navigation, int max)
    {
        ArgumentNullException.ThrowIfNull(navigation);
        List<ResolvedNavigationItem> ticked = [];
        Collect(navigation.Items, ticked);
        IEnumerable<ResolvedNavigationItem> source = ticked.Count > 0
            ? ticked
            : navigation.Items.Where(i => i.CanRender && i.HasLink && !i.Heading);
        return source
            .Take(Math.Max(0, max))
            .Select(i =>
            {
                string label = i.DockLabel ?? i.Label;
                return new DockEntry(label, i.Link, i.Icon ?? GuessIcon(i.Label, i.Link.Href), i.IsActive, i.IsAncestorActive);
            })
            .ToArray();
    }

    /// <summary>
    /// An icon for an entry without one, from words in its label (Home, Contact, Shop, Blog, …); the home page link
    /// gets the house. Anything else gets the plain link icon.
    /// </summary>
    public static string GuessIcon(string label, string? href)
    {
        if (href is "/" or "")
        {
            return "home";
        }

        string text = label.ToLowerInvariant();
        foreach ((string icon, string[] words) in IconWords)
        {
            if (words.Any(w => text.Contains(w, StringComparison.Ordinal)))
            {
                return icon;
            }
        }

        return "link";
    }

    private static readonly (string Icon, string[] Words)[] IconWords =
    [
        ("home", ["home", "start"]),
        ("mail", ["contact", "mail", "enquir", "inquir", "get in touch"]),
        ("phone", ["call", "phone"]),
        ("calendar", ["book", "event", "calendar", "schedule", "agenda", "reserv", "appointment"]),
        ("shopping-bag", ["shop", "store", "product", "cart", "buy", "order"]),
        ("newspaper", ["blog", "news", "article", "journal", "press", "insight", "stories"]),
        ("dollar", ["pric", "plan", "cost", "rate"]),
        ("users", ["team", "people", "staff", "careers", "jobs"]),
        ("heart", ["treatment", "therap", "care", "clinic", "health", "wellness"]),
        ("grid", ["service", "solution", "feature", "menu", "work", "portfolio", "project", "case"]),
        ("map-pin", ["location", "find us", "visit", "where", "map", "direction"]),
        ("info", ["about", "info", "who we", "faq", "help"]),
        ("search", ["search"]),
        ("user", ["account", "login", "log in", "sign in", "profile"]),
    ];

    /// <summary>
    /// The dock for a header, or an empty string when its Header Design has no dock, the page hides the navigation
    /// (landing pages), or there is nothing to show.
    /// </summary>
    /// <param name="header">The header as rendered (design, buttons, theme scope).</param>
    /// <param name="navigation">The header's main navigation.</param>
    /// <param name="hasMenu">True when the header renders its phone menu, which the dock's Menu entry opens.</param>
    /// <param name="phone">The site's public phone number, for the Call entry.</param>
    public static string Render(HeaderRenderModel header, ResolvedNavigation navigation, bool hasMenu, string? phone)
    {
        ArgumentNullException.ThrowIfNull(header);
        HeaderDesign design = header.Design ?? new HeaderDesign();
        if (!design.HasDock || !header.ShowNavigation)
        {
            return string.Empty;
        }

        int max = int.TryParse(design.DockItems, out int n) ? n : DefaultItems;
        bool menu = hasMenu && design.DockMenu != "header";
        DockEntry? action = Action(header, design.DockAction, phone);
        List<DockEntry> entries = Entries(navigation, max)
            .Where(e => action is null || !SameTarget(e.Link, action.Link))
            .ToList();
        if (entries.Count == 0 && action is null && !menu)
        {
            return string.Empty;
        }

        string labels = design.DockLabels ?? "below";
        StringBuilder sb = new();
        sb.Append("<nav class=\"umbfy-dock umbfy-dock--").Append(E(design.Dock))
            .Append(" umbfy-dock--").Append(E(design.DockStyle ?? "bar"))
            .Append(" umbfy-dock--bg-").Append(E(design.DockBackground ?? "solid"))
            .Append(" umbfy-dock--labels-").Append(E(labels));
        if (design.DockHideOnScroll == true)
        {
            sb.Append(" umbfy-dock--hide-on-scroll");
        }

        if (header.Rtl)
        {
            sb.Append(" rtl");
        }

        sb.Append("\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.QuickLinks)).Append("\" data-umbfy-dock data-umbfy-theme=\"").Append(E(header.ThemeScopeAttribute)).Append("\">");
        sb.Append("<ul class=\"umbfy-dock__list\">");
        // The highlighted entry sits in the middle, where a thumb finds it.
        int middle = action is null ? -1 : entries.Count / 2;
        for (int i = 0; i <= entries.Count; i++)
        {
            if (i == middle)
            {
                AppendEntry(sb, action!, labels, "umbfy-dock__item umbfy-dock__item--action");
            }

            if (i < entries.Count)
            {
                AppendEntry(sb, entries[i], labels, "umbfy-dock__item");
            }
        }

        if (menu)
        {
            sb.Append("<li class=\"umbfy-dock__item umbfy-dock__item--menu\">")
                .Append("<button type=\"button\" class=\"umbfy-dock__link\" aria-expanded=\"false\" aria-controls=\"umbfy-mobile-nav\" data-umbfy-nav-toggle>");
            AppendIcon(sb, "menu", labels);
            sb.Append("<span class=\"").Append(LabelClass(labels)).Append("\">").Append(VisitorTexts.Html(FormTexts.Menu)).Append("</span></button></li>");
        }

        return sb.Append("</ul></nav>").ToString();
    }

    private static DockEntry? Action(HeaderRenderModel header, string? kind, string? phone)
    {
        switch (kind)
        {
            case "button" when header.Configuration.ShowCta
                && header.Cta?.Buttons.FirstOrDefault(b => b.Link.CanRender) is { } button:
                return new DockEntry(button.Link.Label, button.Link, button.Icon ?? GuessIcon(button.Link.Label, button.Link.Href), false, false);
            case "phone" when TelephoneHref(phone) is { } tel:
                return new DockEntry(VisitorTexts.Current[FormTexts.Call], new UmbfyLink(UmbfyLinkKind.External, VisitorTexts.Current[FormTexts.Call], tel, AriaLabel: VisitorTexts.Current.Format(FormTexts.CallNumber, phone!.Trim())), "phone", false, false);
            default:
                return null;
        }
    }

    private static void AppendEntry(StringBuilder sb, DockEntry entry, string labels, string itemClass)
    {
        sb.Append("<li class=\"").Append(itemClass).Append("\"><a class=\"umbfy-dock__link");
        if (entry.Current || entry.InSection)
        {
            sb.Append(" umbfy-dock__link--active");
        }

        sb.Append("\" href=\"").Append(E(entry.Link.Href)).Append('"');
        if (entry.Current)
        {
            sb.Append(" aria-current=\"page\"");
        }

        if (!string.IsNullOrEmpty(entry.Link.Target))
        {
            sb.Append(" target=\"").Append(E(entry.Link.Target)).Append('"');
        }

        if (!string.IsNullOrEmpty(entry.Link.Rel))
        {
            sb.Append(" rel=\"").Append(E(entry.Link.Rel)).Append('"');
        }

        if (!string.IsNullOrEmpty(entry.Link.AriaLabel))
        {
            sb.Append(" aria-label=\"").Append(E(entry.Link.AriaLabel)).Append('"');
        }

        sb.Append('>');
        AppendIcon(sb, entry.Icon, labels);
        sb.Append("<span class=\"").Append(LabelClass(labels)).Append("\">").Append(E(entry.Label)).Append("</span></a></li>");
    }

    private static void AppendIcon(StringBuilder sb, string icon, string labels)
    {
        if (labels != "text")
        {
            sb.Append("<span class=\"umbfy-dock__icon\" data-icon=\"").Append(E(icon)).Append("\" aria-hidden=\"true\"></span>");
        }
    }

    // Icons only: the label stays in the markup for screen readers.
    private static string LabelClass(string labels) =>
        labels == "icons" ? "umbfy-dock__label umbfy-visually-hidden" : "umbfy-dock__label";

    private static void Collect(IEnumerable<ResolvedNavigationItem> items, List<ResolvedNavigationItem> ticked)
    {
        foreach (ResolvedNavigationItem item in items.Where(i => i.CanRender))
        {
            if (item.Dock && item.HasLink && !item.Heading)
            {
                ticked.Add(item);
            }

            Collect(item.Children, ticked);
        }
    }

    private static bool SameTarget(UmbfyLink a, UmbfyLink b) =>
        !string.IsNullOrEmpty(a.Href) && string.Equals(a.Href.TrimEnd('/'), b.Href?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);

    private static string? TelephoneHref(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
        {
            return null;
        }

        string digits = new(phone.Where(c => char.IsDigit(c) || c == '+').ToArray());
        return digits.Count(char.IsDigit) >= 3 ? "tel:" + digits : null;
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
