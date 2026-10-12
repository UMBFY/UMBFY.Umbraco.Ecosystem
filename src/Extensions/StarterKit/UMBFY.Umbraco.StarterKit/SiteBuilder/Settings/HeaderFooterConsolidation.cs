using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>
/// SK-08.10: headers and footers are designed only on Header and Footer nodes (Navigation). Site Settings and
/// Global Defaults keep just the Website Header / Website Footer pickers. This class decides, from stored values
/// only, what a website's header or footer node must hold so that every page renders exactly as before.
/// It mirrors the settings chain: text, picker and JSON fields come from the website, else Global Defaults;
/// switches come from the website itself (empty = the switch's default).
/// </summary>
public static class HeaderFooterConsolidation
{
    /// <summary>One kind of node (header or footer) and the fields it carries.</summary>
    public sealed record Kind(
        string Name,
        string NodeName,
        string DocumentType,
        string Picker,
        IReadOnlyList<string> Fields,
        IReadOnlyDictionary<string, bool> Switches,
        IReadOnlyList<string>? OwnOnly = null);

    public static Kind Header { get; } = new(
        "header",
        "Website header",
        SiteBuilderAliases.HeaderDocumentType,
        SiteBuilderAliases.WebsiteHeader,
        [
            SiteBuilderAliases.HeaderVariant, SiteBuilderAliases.Menu, SiteBuilderAliases.HeaderButtons,
            SiteBuilderAliases.UtilityMenu, SiteBuilderAliases.HeaderDesign, HeaderBuilderAliases.HeaderLayout,
        ],
        new Dictionary<string, bool>
        {
            [SiteBuilderAliases.StickyHeader] = true,
            [SiteBuilderAliases.TransparentHeader] = false,
            [SiteBuilderAliases.UtilityBar] = false,
        },
        // A website's own Menu Design styles its own menu: it needs its own header for that.
        [SiteBuilderAliases.MenuDesign]);

    public static Kind Footer { get; } = new(
        "footer",
        "Website footer",
        SiteBuilderAliases.FooterDocumentType,
        SiteBuilderAliases.WebsiteFooter,
        [
            SiteBuilderAliases.FooterVariant, SiteBuilderAliases.FooterColumns, SiteBuilderAliases.Copyright,
            SiteBuilderAliases.FooterCtaHeading, SiteBuilderAliases.FooterCtaText, SiteBuilderAliases.FooterCtaButtons,
            SiteBuilderAliases.LegalLinks, SiteBuilderAliases.FooterNewsletter, SiteBuilderAliases.FooterDesign,
            FooterBuilderAliases.FooterLayout,
        ],
        new Dictionary<string, bool>
        {
            [SiteBuilderAliases.ShowContact] = true,
            [SiteBuilderAliases.ShowSocialLinks] = true,
        });

    /// <summary>
    /// Fields removed from Site Settings and Global Defaults once every website has been moved. The pickers stay.
    /// Simple Menu Links is removed too: a Menu (or an automatic menu) replaces it.
    /// </summary>
    public static IReadOnlyList<string> RemovedFromSettings { get; } =
    [
        .. Header.Fields, .. Header.Switches.Keys, HeaderBuilderAliases.HeaderLayoutPreview,
        .. Footer.Fields, .. Footer.Switches.Keys, FooterBuilderAliases.FooterLayoutPreview,
        SiteBuilderAliases.MenuDesign, SiteBuilderAliases.MainNavigation,
    ];

    /// <summary>Stored values of one settings node (one version): alias → value as the content service returns it.</summary>
    public sealed record Values(IReadOnlyDictionary<string, object?> Stored)
    {
        public object? this[string alias] => Stored.TryGetValue(alias, out object? value) ? value : null;
    }

    /// <summary>
    /// What a website's own node must hold, or null when it needs none: its picker already points at a header
    /// (its own fields were never shown), or it has nothing of its own and inherits Global Defaults' node.
    /// For Global Defaults itself pass <paramref name="global"/> as null.
    /// </summary>
    /// <param name="kind">Header or footer.</param>
    /// <param name="own">The website's stored values (one version).</param>
    /// <param name="global">Global Defaults' stored values, or null when planning Global Defaults itself.</param>
    /// <param name="pickerResolves">Whether the effective picker (the website's, else Global Defaults') points at a live node of this kind.</param>
    public static IReadOnlyDictionary<string, object?>? Plan(Kind kind, Values own, Values? global, bool pickerResolves)
    {
        if (pickerResolves)
        {
            return null;
        }

        Dictionary<string, object?> plan = new(StringComparer.Ordinal);
        bool differs = global is null;
        foreach (string field in kind.Fields)
        {
            if (HasValue(own[field]))
            {
                plan[field] = own[field];
                differs = true;
            }
            else if (global is not null && HasValue(global[field]))
            {
                plan[field] = global[field];
            }
        }

        if (global is not null && (kind.OwnOnly ?? []).Any(field => HasValue(own[field])))
        {
            differs = true;
        }

        foreach ((string field, bool fallback) in kind.Switches)
        {
            bool mine = Switch(own[field], fallback);
            plan[field] = mine ? 1 : 0;
            if (global is not null && mine != Switch(global[field], fallback))
            {
                differs = true;
            }
        }

        return differs ? plan : null;
    }

    /// <summary>The picker value that applies: the website's when it has one, else Global Defaults' (as the settings chain does).</summary>
    public static object? EffectivePicker(Kind kind, Values own, Values? global) =>
        HasValue(own[kind.Picker]) ? own[kind.Picker] : global?[kind.Picker];

    /// <summary>The website's own Menu Design (or Global Defaults' when it has none), or null.</summary>
    public static object? EffectiveMenuDesign(Values own, Values? global) =>
        HasValue(own[SiteBuilderAliases.MenuDesign]) ? own[SiteBuilderAliases.MenuDesign]
        : global is not null && HasValue(global[SiteBuilderAliases.MenuDesign]) ? global[SiteBuilderAliases.MenuDesign]
        : null;

    /// <summary>
    /// A stored value counts when it holds something: not null, blank, "[]", "{}", or an empty block list or grid
    /// (the same rule the settings chain applies to published values).
    /// </summary>
    public static bool HasValue(object? stored)
    {
        switch (stored)
        {
            case null:
                return false;
            case string text:
            {
                string trimmed = text.Trim();
                if (trimmed.Length == 0 || trimmed is "[]" or "{}" or "null")
                {
                    return false;
                }

                if (trimmed[0] is not ('{' or '['))
                {
                    return true;
                }

                try
                {
                    return JsonNode.Parse(trimmed) switch
                    {
                        JsonArray array => array.Count > 0,
                        JsonObject block when block.ContainsKey("contentData") => block["contentData"] is JsonArray { Count: > 0 },
                        JsonObject json => json.Count > 0,
                        _ => true,
                    };
                }
                catch (JsonException)
                {
                    return true;
                }
            }

            default:
                return true;
        }
    }

    internal static bool Switch(object? stored, bool fallback) => stored switch
    {
        null => fallback,
        bool b => b,
        int i => i != 0,
        long l => l != 0,
        string s when string.IsNullOrWhiteSpace(s) => fallback,
        string s => s.Trim() is "1" or "true" or "True",
        _ => fallback,
    };
}

/// <summary>Editor texts of the SK-08.10 model, shared by the installer (new installs) and the upgrade (existing ones).</summary>
public static class HeaderFooterTexts
{
    public const string WebsiteHeader =
        "The header of every page of this website: a Header from Navigation (open it there to change the style, menu, " +
        "buttons and design). Leave empty to use Global Defaults' header. A page can still choose another Header (Layout tab).";

    public const string WebsiteFooter =
        "The footer of every page of this website: a Footer from Navigation (open it there to change it). Leave empty " +
        "to use Global Defaults' footer. A page can still choose another Footer (Layout tab).";

    public const string HeaderType =
        "A header: style, menu, buttons, design or a custom layout. Pick it as the Website Header (Settings › Header & Menu) " +
        "or on a page's Layout tab (that page and the pages below it).";

    public const string FooterType =
        "A footer: style, links, call to action, design or a custom layout. Pick it as the Website Footer (Settings › Footer) " +
        "or on a page's Layout tab (that page and the pages below it).";

    public const string MenuType =
        "A reusable menu with dropdowns and mega menus, and its look (Menu Design). Choose it on a Header. Without entries " +
        "it lists your pages automatically.";

    public const string MenuPicker =
        "A Menu from Navigation (with dropdowns and mega menus). Leave empty, or pick a Menu without entries, for an automatic menu from your pages.";

    public const string MenuDesign = "The look of this menu's dropdowns and mega menus. Leave on Default to follow the website's theme.";
}
