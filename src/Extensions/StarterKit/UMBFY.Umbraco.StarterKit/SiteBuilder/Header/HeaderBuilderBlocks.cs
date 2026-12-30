using System.Globalization;
using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Menus;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>A menu for a header block, resolved for the current page, with the Menu Design that applies.</summary>
public sealed record HeaderMenu(ResolvedNavigation Navigation, MenuDesign? Design, string? Name);

/// <summary>
/// What a custom header (SK-08.7) needs while its blocks render: the site's header content, and the phone menu
/// collected from the blocks in order. One instance per header render; blocks render sequentially.
/// </summary>
public sealed class HeaderBuildState
{
    private readonly List<string> _drawer = [];

    public HeaderBuildState(
        HeaderRenderModel header,
        Func<IPublishedContent?, HeaderMenu> menuFor,
        UmbfyContactDetails contact,
        IReadOnlyList<ResolvedSocialLink> social)
    {
        Header = header;
        MenuFor = menuFor;
        Contact = contact;
        Social = social;
    }

    public HeaderRenderModel Header { get; }

    public Func<IPublishedContent?, HeaderMenu> MenuFor { get; }

    public UmbfyContactDetails Contact { get; }

    public IReadOnlyList<ResolvedSocialLink> Social { get; }

    /// <summary>True once the first Menu block rendered: it is the main navigation and owns the menu button.</summary>
    public bool HasPrimaryMenu { get; private set; }

    /// <summary>The phone menu's content: the main navigation, then the other parts in block order.</summary>
    public IReadOnlyList<string> Drawer => _drawer;

    /// <summary>The main navigation (the first Menu block's menu); the bottom dock takes its entries from it.</summary>
    public ResolvedNavigation? PrimaryNavigation { get; set; }

    /// <summary>Claims the main navigation (the first menu); later menus are secondary.</summary>
    public bool ClaimPrimary()
    {
        if (HasPrimaryMenu)
        {
            return false;
        }

        HasPrimaryMenu = true;
        return true;
    }

    /// <summary>
    /// Adds a part to the phone menu. The main navigation always comes first, so a top bar above the main bar
    /// never pushes it down; everything else keeps block order.
    /// </summary>
    public void AddToDrawer(string html, bool first = false)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return;
        }

        if (first)
        {
            _drawer.Insert(0, html);
        }
        else
        {
            _drawer.Add(html);
        }
    }
}

/// <summary>A header row: its zones (already rendered) and look.</summary>
public sealed record HeaderRowRenderModel(
    string RowClasses,
    string? RowStyle,
    string InnerClasses,
    string? InnerStyle,
    string? AnchorId,
    string Start,
    string Center,
    string End);

/// <summary>Shared by every header item: its classes (kind, phone menu, visibility).</summary>
public sealed record HeaderItemFrame(string CssClasses);

public sealed record HeaderLogoRenderModel(HeaderItemFrame Frame, BrandIdentity Brand);

public sealed record HeaderMenuRenderModel(HeaderItemFrame Frame, string NavigationHtml, bool Primary);

public sealed record HeaderLinksRenderModel(HeaderItemFrame Frame, string Label, IReadOnlyList<UmbfyLink> Links);

public sealed record HeaderContactRenderModel(HeaderItemFrame Frame, string? Phone, string? Email);

public sealed record HeaderTextRenderModel(HeaderItemFrame Frame, string Text, UmbfyLink? Link, string Style);

/// <summary>Header Search (SK-08.9): a GET form to the website's search results page.</summary>
public sealed record HeaderSearchRenderModel(HeaderItemFrame Frame, string ResultsUrl, string Placeholder, string Style, string InputId);

/// <summary>One language of the switcher: its link, code, label and whether it is the language being shown.</summary>
public sealed record HeaderLanguage(string Code, string Label, string Href, bool Current);

/// <summary>Header Language Switcher (SK-08.9).</summary>
public sealed record HeaderLanguagesRenderModel(HeaderItemFrame Frame, IReadOnlyList<HeaderLanguage> Languages, string Style);

/// <summary>
/// Header Builder rows and items (SK-08.7). Items read the site's header content from
/// <see cref="UmbfyRenderContext.Header"/>, so they only render inside a custom header. Each block has a view
/// folder (<c>HeaderRow</c>, <c>HeaderLogo</c>, <c>HeaderMenu</c>, …) that a site can override with Razor.
/// </summary>
public sealed class HeaderBuilderBlockMapper : IUmbfyBlockMapper
{
    private readonly BlockMappingServices _services;
    private readonly IFoundationMarkupRenderer _foundation;

    public HeaderBuilderBlockMapper(BlockMappingServices services, IFoundationMarkupRenderer foundation)
    {
        _services = services;
        _foundation = foundation;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [HeaderBuilderAliases.Row, .. HeaderBuilderAliases.Items];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        if (context.Render.Header is not { } state)
        {
            return null;
        }

        return context.ContentTypeAlias == HeaderBuilderAliases.Row ? MapRow(context) : MapItem(context, state);
    }

    private UmbfyBlockView? MapRow(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden || PublishedValues.Bool(context.Settings, SiteBuilderAliases.HideBlock))
        {
            return null;
        }

        string start = context.Area(HeaderBuilderAliases.ZoneStart);
        string center = context.Area(HeaderBuilderAliases.ZoneCenter);
        string end = context.Area(HeaderBuilderAliases.ZoneEnd);
        if (string.IsNullOrWhiteSpace(start) && string.IsNullOrWhiteSpace(center) && string.IsNullOrWhiteSpace(end))
        {
            return null;
        }

        IPublishedElement? s = context.Settings;
        string shape = HeaderBuilderChoices.Pick(HeaderBuilderChoices.Shapes, PublishedValues.Text(s, HeaderBuilderAliases.Shape));
        string height = HeaderBuilderChoices.Pick(HeaderBuilderChoices.Heights, PublishedValues.Text(s, HeaderBuilderAliases.Height));
        string edge = HeaderBuilderChoices.Pick(HeaderBuilderChoices.Edges, PublishedValues.Text(s, HeaderBuilderAliases.Edge));

        List<string> row = ["umbfy-header-row", "umbfy-header-row--" + shape, "umbfy-header-row--h-" + height, "umbfy-header-row--edge-" + edge];
        if (string.IsNullOrWhiteSpace(center))
        {
            row.Add("umbfy-header-row--no-center");
        }

        // A floating bar carries its own look on the bar itself; the row around it stays transparent.
        bool floating = shape == "floating";
        List<string> inner = ["umbfy-header-row__inner", "umbfy-container"];
        (floating ? inner : row).AddRange(look.Classes);

        HeaderRowRenderModel model = new(
            string.Join(' ', row.Distinct(StringComparer.Ordinal)),
            floating ? null : look.InlineStyle,
            string.Join(' ', inner.Distinct(StringComparer.Ordinal)),
            floating ? look.InlineStyle : null,
            look.AnchorId,
            start,
            center,
            end);
        return new UmbfyBlockView(null, "HeaderRow", shape, model, () => HeaderBuilderMarkup.RenderRow(model));
    }

    private UmbfyBlockView? MapItem(UmbfyBlockContext context, HeaderBuildState state)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden || PublishedValues.Bool(context.Settings, SiteBuilderAliases.HideBlock))
        {
            return null;
        }

        IPublishedElement c = context.Content;
        string kind = context.ContentTypeAlias["umbfyHeader".Length..].ToLowerInvariant();
        // The logo never moves into the phone menu. Menus always do: the main menu keeps its button in the bar,
        // further menus leave nothing behind. Everything else follows "Move into the Phone Menu".
        HeaderMenu? menuForItem = null;
        bool primary = false;
        if (context.ContentTypeAlias == HeaderBuilderAliases.Menu)
        {
            menuForItem = state.MenuFor(PublishedValues.Content(c, "menu"));
            if (!menuForItem.Navigation.Items.Any(i => i.CanRender))
            {
                return null;
            }

            primary = state.ClaimPrimary();
        }

        bool inDrawer = kind switch
        {
            "logo" => false,
            "menu" => !primary,
            _ => PublishedValues.Bool(context.Settings, HeaderBuilderAliases.InPhoneMenu, defaultValue: true),
        };
        List<string> classes = ["umbfy-header-item", "umbfy-header-" + kind];
        if (inDrawer)
        {
            classes.Add("umbfy-header-item--in-drawer");
        }

        classes.AddRange(look.Classes);
        HeaderItemFrame frame = new(string.Join(' ', classes.Distinct(StringComparer.Ordinal)));

        switch (context.ContentTypeAlias)
        {
            case HeaderBuilderAliases.Logo:
            {
                string size = HeaderBuilderChoices.Pick(HeaderBuilderChoices.LogoSizes, PublishedValues.Text(c, "size"));
                BrandIdentity brand = size == "site" ? state.Header.Brand : state.Header.Brand with { LogoSize = size };
                HeaderLogoRenderModel model = new(frame, brand);
                return View("HeaderLogo", model, () => HeaderBuilderMarkup.RenderLogo(model, _foundation.RenderBranding(brand, darkModeLogo: true)));
            }

            case HeaderBuilderAliases.Menu:
            {
                HeaderMenu menu = menuForItem!;
                string designClasses = menu.Design is { } design ? string.Concat(design.CssClasses().Select(css => " " + css)) : string.Empty;
                string label = primary ? VisitorTexts.Current[FormTexts.PrimaryNavigation] : menu.Name ?? VisitorTexts.Current[FormTexts.SecondaryNavigation];
                string desktop = _foundation.RenderNavigation(menu.Navigation, primary ? "umbfy-primary-nav" : null, label, designClasses);
                if (primary)
                {
                    state.PrimaryNavigation = menu.Navigation;
                }

                state.AddToDrawer(_foundation.RenderNavigation(menu.Navigation with { DisplayVariant = "mobile" }, primary ? "umbfy-mobile-nav-list" : null, label, string.Empty), first: primary);
                HeaderMenuRenderModel model = new(frame, desktop, primary);
                return View("HeaderMenu", model, () => HeaderBuilderMarkup.RenderMenu(model));
            }

            case HeaderBuilderAliases.Links:
            {
                IPublishedContent? menu = PublishedValues.Content(c, "menu");
                IReadOnlyList<UmbfyLink> links = menu is not null
                    ? state.MenuFor(menu).Navigation.Items.Where(i => i.CanRender).Select(i => i.Link).ToArray()
                    : _services.Links.ResolveMany(PublishedValues.Links(c, "links")).Where(l => l.CanRender).ToArray();
                if (links.Count == 0)
                {
                    return null;
                }

                HeaderLinksRenderModel model = new(frame, menu is null ? "Quick links" : PublishedContentCompat.DisplayName(menu), links);
                string html = HeaderBuilderMarkup.RenderLinks(model);
                if (inDrawer)
                {
                    state.AddToDrawer(HeaderBuilderMarkup.RenderLinks(model with { Frame = new HeaderItemFrame("umbfy-mobile-nav__section umbfy-header-links") }));
                }

                return View("HeaderLinks", model, () => html);
            }

            case HeaderBuilderAliases.Buttons:
            {
                if (_services.ButtonGroup(c, "buttons", legacyAlias: "-", ButtonGroupAppearance.HeroDefaults) is not { } buttons)
                {
                    return null;
                }

                string group = _foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(buttons, ButtonGroupAppearance.HeroDefaults, "umbfy-header-buttons__group"));
                if (inDrawer)
                {
                    state.AddToDrawer("<div class=\"umbfy-mobile-nav__section umbfy-header-buttons\">" +
                        _foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(buttons, ButtonGroupAppearance.HeroDefaults, "umbfy-mobile-nav__cta")) + "</div>");
                }

                return View("HeaderButtons", new { Frame = frame, Buttons = buttons }, () => "<div class=\"" + E(frame.CssClasses) + "\">" + group + "</div>");
            }

            case HeaderBuilderAliases.Contact:
            {
                HeaderContactRenderModel model = new(
                    frame,
                    PublishedValues.Bool(c, "showPhone", defaultValue: true) ? state.Contact.Phone : null,
                    PublishedValues.Bool(c, "showEmail", defaultValue: true) ? state.Contact.Email : null);
                if (model.Phone is null && model.Email is null)
                {
                    return null;
                }

                if (inDrawer)
                {
                    state.AddToDrawer(HeaderBuilderMarkup.RenderContact(model with { Frame = new HeaderItemFrame("umbfy-mobile-nav__section umbfy-header-contact") }));
                }

                return View("HeaderContact", model, () => HeaderBuilderMarkup.RenderContact(model));
            }

            case HeaderBuilderAliases.Social:
            {
                IReadOnlyList<ResolvedSocialLink> social = state.Social.Where(l => l.CanRender).ToArray();
                if (social.Count == 0)
                {
                    return null;
                }

                string style = HeaderBuilderChoices.Pick(HeaderBuilderChoices.SocialStyles, PublishedValues.Text(c, "style"));
                string links = _foundation.RenderSocialLinks(social);
                if (inDrawer)
                {
                    state.AddToDrawer("<div class=\"umbfy-mobile-nav__section umbfy-header-social\">" + links + "</div>");
                }

                return View("HeaderSocial", new { Frame = frame, Links = social, Style = style },
                    () => "<div class=\"" + E(frame.CssClasses) + " umbfy-header-social--" + style + "\">" + links + "</div>");
            }

            case HeaderBuilderAliases.Text:
            {
                if (PublishedValues.Text(c, "text") is not { } text)
                {
                    return null;
                }

                UmbfyLink? link = PublishedValues.Link(c, "link") is { } input ? _services.Links.Resolve(input) : null;
                HeaderTextRenderModel model = new(frame, text, link is { CanRender: true } ? link : null,
                    HeaderBuilderChoices.Pick(HeaderBuilderChoices.TextStyles, PublishedValues.Text(c, "style")));
                if (inDrawer)
                {
                    state.AddToDrawer(HeaderBuilderMarkup.RenderText(model with { Frame = new HeaderItemFrame("umbfy-mobile-nav__section umbfy-header-text") }));
                }

                return View("HeaderText", model, () => HeaderBuilderMarkup.RenderText(model));
            }

            case HeaderBuilderAliases.Search:
            {
                // A search box without a results page would lead nowhere.
                if (PublishedValues.Content(c, "resultsPage") is not { } results || SafePageUrl(results) is not { } resultsUrl)
                {
                    return null;
                }

                string placeholder = PublishedValues.Text(c, "placeholder") ?? VisitorTexts.Current[FormTexts.Search];
                string style = HeaderBuilderChoices.Pick(HeaderBuilderChoices.SearchStyles, PublishedValues.Text(c, "style"));
                HeaderSearchRenderModel model = new(frame, resultsUrl, placeholder, style, "umbfy-search-" + context.InstanceId);
                if (inDrawer)
                {
                    // In the phone menu the box is always open and full width.
                    state.AddToDrawer(HeaderBuilderMarkup.RenderSearch(model with
                    {
                        Frame = new HeaderItemFrame("umbfy-mobile-nav__section umbfy-header-search"),
                        Style = "box",
                        InputId = model.InputId + "-m",
                    }));
                }

                return View("HeaderSearch", model, () => HeaderBuilderMarkup.RenderSearch(model));
            }

            case HeaderBuilderAliases.Languages:
            {
                IReadOnlyList<HeaderLanguage> languages = Languages(context, c);
                if (languages.Count < 2)
                {
                    return null;
                }

                string style = HeaderBuilderChoices.Pick(HeaderBuilderChoices.LanguageStyles, PublishedValues.Text(c, "style"));
                HeaderLanguagesRenderModel model = new(frame, languages, style);
                if (inDrawer)
                {
                    state.AddToDrawer(HeaderBuilderMarkup.RenderLanguages(model with { Frame = new HeaderItemFrame("umbfy-mobile-nav__section umbfy-header-languages"), Style = "inline" }));
                }

                return View("HeaderLanguages", model, () => HeaderBuilderMarkup.RenderLanguages(model));
            }

            default:
                return null;
        }
    }

    /// <summary>
    /// The current page in each language of the website (a page that isn't translated links to that language's
    /// home), then the editor's links to languages that are separate websites.
    /// </summary>
    private IReadOnlyList<HeaderLanguage> Languages(UmbfyBlockContext context, IPublishedElement c)
    {
        bool names = HeaderBuilderChoices.Pick(HeaderBuilderChoices.LanguageLabels, PublishedValues.Text(c, "label")) == "name";
        string current = CultureInfo.CurrentUICulture.Name;
        List<HeaderLanguage> languages = [];
        if (context.Render.CurrentPage is { } page)
        {
            IPublishedContent home = Settings.UmbfySiteSettingsService.HomeOf(page);
            IReadOnlyList<string> cultures = PublishedContentCompat.Cultures(home);
            if (cultures.Count == 0 && SafePageUrl(home) is { } homeUrl && current.Length > 0)
            {
                // A single-language website: it is the current language; the editor's links add the others.
                languages.Add(new HeaderLanguage(current, LanguageLabel(current, names), homeUrl, Current: true));
            }

            foreach (string culture in cultures)
            {
                string? href = PublishedContentCompat.Cultures(page).Contains(culture, StringComparer.OrdinalIgnoreCase)
                    ? SafePageUrl(page, culture)
                    : null;
                href ??= SafePageUrl(home, culture);
                if (href is not null)
                {
                    languages.Add(new HeaderLanguage(culture, LanguageLabel(culture, names), href,
                        string.Equals(culture, current, StringComparison.OrdinalIgnoreCase)));
                }
            }
        }

        foreach (UmbfyLink link in PublishedValues.Links(c, "links").Select(_services.Links.Resolve).Where(l => l.CanRender))
        {
            string code = link.Label.Trim();
            if (languages.All(l => !string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase)))
            {
                languages.Add(new HeaderLanguage(code, LanguageLabel(code, names), link.Href!, Current: false));
            }
        }

        return languages;
    }

    /// <summary>"EN" or the language's own name ("Deutsch"); a label that isn't a culture code stays as written.</summary>
    internal static string LanguageLabel(string culture, bool names)
    {
        try
        {
            CultureInfo info = CultureInfo.GetCultureInfo(culture);
            if (!string.IsNullOrEmpty(info.Name))
            {
                // The language's own name without the region: "Deutsch", not "Deutsch (Deutschland)".
                CultureInfo language = info.IsNeutralCulture || string.IsNullOrEmpty(info.Parent.Name) ? info : info.Parent;
                return names
                    ? info.TextInfo.ToTitleCase(language.NativeName)
                    : info.TwoLetterISOLanguageName.ToUpperInvariant();
            }
        }
        catch (CultureNotFoundException)
        {
        }

        return culture;
    }

    private static string? SafePageUrl(IPublishedContent page, string? culture = null)
    {
        try
        {
            string url = page.Url(culture);
            return string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static UmbfyBlockView View(string folder, object model, Func<string> fallback) => new(null, folder, "default", model, fallback);

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

/// <summary>Built-in markup of the Header Builder (used when a site has no Razor view for a block).</summary>
public static class HeaderBuilderMarkup
{
    /// <summary>
    /// The custom header around its rendered rows: the same &lt;header&gt; contract as the Header Styles (sticky,
    /// transparent over a Hero, Header Design classes, hide on scroll), plus the phone menu built from the blocks.
    /// </summary>
    public static string RenderHeader(HeaderRenderModel header, string rowsHtml, HeaderBuildState state)
    {
        HeaderDesign design = header.Design ?? new HeaderDesign();
        StringBuilder sb = new();
        sb.Append("<header class=\"umbfy-component umbfy-component--header umbfy-header--custom");
        if (header.Configuration.Sticky)
        {
            sb.Append(" umbfy-header--sticky");
        }

        if (header.Configuration.Transparent)
        {
            sb.Append(" umbfy-header--transparent");
        }

        if (header.Rtl)
        {
            sb.Append(" rtl");
        }

        if (state.HasPrimaryMenu)
        {
            sb.Append(" umbfy-header--has-drawer");
        }

        if (rowsHtml.Contains("umbfy-header-row--floating", StringComparison.Ordinal))
        {
            sb.Append(" umbfy-header--has-floating");
        }

        // Header Design's look, scrolling and phone options apply; its layout options (logo, menu and button
        // positions) belong to the Header Styles: in a custom header the rows decide.
        foreach (string css in design.CssClasses().Where(c => !IsStyleLayoutClass(c)))
        {
            sb.Append(' ').Append(E(css));
        }

        sb.Append("\" data-umbfy-component=\"header\" data-umbfy-variant=\"custom\" data-umbfy-theme=\"").Append(E(header.ThemeScopeAttribute)).Append("\">");
        sb.Append(rowsHtml);
        if (state.HasPrimaryMenu)
        {
            sb.Append("<div id=\"umbfy-mobile-nav\" class=\"umbfy-mobile-nav\" hidden data-umbfy-mobile-nav>");
            sb.Append(design.MobileLayout == "dropdown"
                ? "<div class=\"umbfy-mobile-nav__panel\" role=\"region\" aria-label=\"" + VisitorTexts.Html(FormTexts.MobileNavigation) + "\">"
                : "<div class=\"umbfy-mobile-nav__panel\" role=\"dialog\" aria-modal=\"true\" aria-label=\"" + VisitorTexts.Html(FormTexts.MobileNavigation) + "\">");
            foreach (string part in state.Drawer)
            {
                sb.Append(part);
            }

            sb.Append("<button type=\"button\" class=\"umbfy-mobile-nav__close\" data-umbfy-nav-close>").Append(VisitorTexts.Html(FormTexts.Close)).Append("</button>");
            sb.Append("</div></div>");
        }

        return sb.Append("</header>").ToString();
    }

    public static string RenderRow(HeaderRowRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<div class=\"").Append(E(model.RowClasses)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(E(model.AnchorId)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(model.RowStyle))
        {
            sb.Append(" style=\"").Append(E(model.RowStyle)).Append('"');
        }

        sb.Append(" data-umbfy-component=\"header-row\"><div class=\"").Append(E(model.InnerClasses)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.InnerStyle))
        {
            sb.Append(" style=\"").Append(E(model.InnerStyle)).Append('"');
        }

        sb.Append('>');
        Zone(sb, "start", model.Start);
        if (!string.IsNullOrWhiteSpace(model.Center))
        {
            Zone(sb, "center", model.Center);
        }

        Zone(sb, "end", model.End);
        return sb.Append("</div></div>").ToString();
    }

    public static string RenderLogo(HeaderLogoRenderModel model, string brandingHtml) =>
        "<div class=\"" + E(model.Frame.CssClasses) + "\">" + brandingHtml + "</div>";

    public static string RenderMenu(HeaderMenuRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<div class=\"").Append(E(model.Frame.CssClasses)).Append("\">").Append(model.NavigationHtml);
        if (model.Primary)
        {
            sb.Append("<button type=\"button\" class=\"umbfy-header__menu-toggle\" aria-expanded=\"false\" aria-controls=\"umbfy-mobile-nav\" data-umbfy-nav-toggle>")
                .Append("<span class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.MenuOpen)).Append("</span><span aria-hidden=\"true\">☰</span></button>");
        }

        return sb.Append("</div>").ToString();
    }

    public static string RenderLinks(HeaderLinksRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<nav class=\"").Append(E(model.Frame.CssClasses)).Append("\" aria-label=\"").Append(E(model.Label)).Append("\"><ul>");
        foreach (UmbfyLink link in model.Links)
        {
            sb.Append("<li><a href=\"").Append(E(link.Href)).Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(E(link.Target)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.Rel))
            {
                sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
            }

            sb.Append('>').Append(E(link.Label)).Append("</a></li>");
        }

        return sb.Append("</ul></nav>").ToString();
    }

    public static string RenderContact(HeaderContactRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<ul class=\"").Append(E(model.Frame.CssClasses)).Append("\">");
        if (model.Phone is { } phone)
        {
            sb.Append("<li><a href=\"tel:").Append(E(new string(phone.Where(ch => char.IsDigit(ch) || ch == '+').ToArray())))
                .Append("\"><span data-icon=\"phone\" aria-hidden=\"true\"></span>").Append(E(phone)).Append("</a></li>");
        }

        if (model.Email is { } email && email.Contains('@', StringComparison.Ordinal) && !email.Any(char.IsWhiteSpace))
        {
            sb.Append("<li><a href=\"mailto:").Append(E(email)).Append("\"><span data-icon=\"mail\" aria-hidden=\"true\"></span>").Append(E(email)).Append("</a></li>");
        }

        return sb.Append("</ul>").ToString();
    }

    public static string RenderText(HeaderTextRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<p class=\"").Append(E(model.Frame.CssClasses)).Append(" umbfy-header-text--").Append(E(model.Style)).Append("\">")
            .Append("<span>").Append(E(model.Text)).Append("</span>");
        if (model.Link is { } link)
        {
            sb.Append(" <a href=\"").Append(E(link.Href)).Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(E(link.Target)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.Rel))
            {
                sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
            }

            sb.Append('>').Append(E(link.Label)).Append("</a>");
        }

        return sb.Append("</p>").ToString();
    }

    private static bool IsStyleLayoutClass(string css) =>
        css.StartsWith("umbfy-header--logo-", StringComparison.Ordinal) ||
        css.StartsWith("umbfy-header--menu-", StringComparison.Ordinal) ||
        css.StartsWith("umbfy-header--cta-", StringComparison.Ordinal);

    public static string RenderSearch(HeaderSearchRenderModel model)
    {
        string form =
            "<form class=\"umbfy-header-search__form\" role=\"search\" method=\"get\" action=\"" + E(model.ResultsUrl) + "\">" +
            "<label class=\"umbfy-visually-hidden\" for=\"" + E(model.InputId) + "\">" + VisitorTexts.Html(FormTexts.Search) + "</label>" +
            "<input id=\"" + E(model.InputId) + "\" class=\"umbfy-header-search__input\" type=\"search\" name=\"q\" maxlength=\"100\" placeholder=\"" + E(model.Placeholder) + "\" autocomplete=\"off\">" +
            "<button class=\"umbfy-header-search__submit\" type=\"submit\"><span data-icon=\"search\" aria-hidden=\"true\"></span><span class=\"umbfy-visually-hidden\">" + VisitorTexts.Html(FormTexts.Search) + "</span></button>" +
            "</form>";
        return model.Style == "button"
            ? "<details class=\"" + E(model.Frame.CssClasses) + " umbfy-header-search--button\"><summary class=\"umbfy-header-search__toggle\"><span data-icon=\"search\" aria-hidden=\"true\"></span><span class=\"umbfy-visually-hidden\">" + VisitorTexts.Html(FormTexts.Search) + "</span></summary>" + form + "</details>"
            : "<div class=\"" + E(model.Frame.CssClasses) + " umbfy-header-search--box\">" + form + "</div>";
    }

    public static string RenderLanguages(HeaderLanguagesRenderModel model)
    {
        StringBuilder list = new("<ul class=\"umbfy-header-languages__list\">");
        foreach (HeaderLanguage language in model.Languages)
        {
            list.Append("<li><a href=\"").Append(E(language.Href)).Append("\" hreflang=\"").Append(E(language.Code)).Append("\" lang=\"").Append(E(language.Code)).Append('"');
            if (language.Current)
            {
                list.Append(" aria-current=\"true\"");
            }

            list.Append('>').Append(E(language.Label)).Append("</a></li>");
        }

        list.Append("</ul>");
        if (model.Style == "menu")
        {
            HeaderLanguage current = model.Languages.FirstOrDefault(l => l.Current) ?? model.Languages[0];
            return "<details class=\"" + E(model.Frame.CssClasses) + " umbfy-header-languages--menu\"><summary aria-label=\"" + VisitorTexts.Html(FormTexts.Language) + ": " + E(current.Label) + "\">" +
                   "<span data-icon=\"globe\" aria-hidden=\"true\"></span>" + E(current.Label) + "</summary>" + list + "</details>";
        }

        return "<nav class=\"" + E(model.Frame.CssClasses) + " umbfy-header-languages--inline\" aria-label=\"" + VisitorTexts.Html(FormTexts.Language) + "\">" + list + "</nav>";
    }

    private static void Zone(StringBuilder sb, string zone, string html) =>
        sb.Append("<div class=\"umbfy-header-zone umbfy-header-zone--").Append(zone).Append("\">").Append(html).Append("</div>");

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
