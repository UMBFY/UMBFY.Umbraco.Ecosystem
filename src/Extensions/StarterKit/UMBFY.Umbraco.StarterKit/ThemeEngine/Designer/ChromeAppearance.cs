namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>THEME-R06: Header appearance palette (layout stays in Header Designer).</summary>
public sealed partial class RecipeHeaderAppearance
{
    /// <summary><c>transparent</c>, <c>solid</c>, or a colour scheme id.</summary>
    public string? Background { get; init; }

    public string? NavText { get; init; }

    public string? NavHover { get; init; }

    public string? NavActive { get; init; }

    public string? DropdownBackground { get; init; }

    public string? DropdownText { get; init; }

    public string? DropdownHoverBackground { get; init; }

    public string? StickyBackground { get; init; }

    public string? StickyNavText { get; init; }

    /// <summary><c>light</c> or <c>dark</c> logo variant hint.</summary>
    public string? LogoVariant { get; init; }

    public string? CtaButtonStyleId { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty =>
        Background is null && NavText is null && NavHover is null && NavActive is null
        && DropdownBackground is null && DropdownText is null && DropdownHoverBackground is null
        && StickyBackground is null && StickyNavText is null && LogoVariant is null
        && CtaButtonStyleId is null;

    public RecipeHeaderAppearance Normalize() => new()
    {
        Background = TokenOrSpecial(Background, "transparent", "solid"),
        NavText = ColorToken(NavText),
        NavHover = ColorToken(NavHover),
        NavActive = ColorToken(NavActive),
        DropdownBackground = ColorToken(DropdownBackground),
        DropdownText = ColorToken(DropdownText),
        DropdownHoverBackground = ColorToken(DropdownHoverBackground),
        StickyBackground = ColorToken(StickyBackground),
        StickyNavText = ColorToken(StickyNavText),
        LogoVariant = ThemeRecipe.Optional(LogoVariant, "light", "dark"),
        CtaButtonStyleId = StyleId(CtaButtonStyleId),
    };

    /// <summary>
    /// A colour value the chrome accepts: a colour scheme id, a theme colour token (<c>color.text.primary</c>) or
    /// a hex colour. Anything else is dropped, so a value can never break out of the generated CSS.
    /// </summary>
    internal static string? ColorToken(string? value)
    {
        string v = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (v.Length == 0)
        {
            return null;
        }

        return ColorSchemes.IsValidId(v) || ColorTokenPattern().IsMatch(v) || HexPattern().IsMatch(v) ? v : null;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^color\.[a-z0-9]+(?:[.-][a-z0-9]+){0,6}$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex ColorTokenPattern();

    [System.Text.RegularExpressions.GeneratedRegex(@"^#(?:[0-9a-f]{3,4}|[0-9a-f]{6}|[0-9a-f]{8})$", System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex HexPattern();

    internal static string? TokenOrSpecial(string? value, params string[] special)
    {
        string? v = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(v))
        {
            return null;
        }

        if (special.Contains(v, StringComparer.Ordinal))
        {
            return v;
        }

        return ColorToken(v);
    }

    internal static string? StyleId(string? value)
    {
        string? v = (value ?? string.Empty).Trim().ToLowerInvariant();
        return ColorSchemes.IsValidId(v) || StyleRegistry.IsButtonId(v) ? v : null;
    }
}

/// <summary>THEME-R06: Footer appearance palette (layout stays in Footer Designer).</summary>
public sealed class RecipeFooterAppearance
{
    public string? Background { get; init; }

    public string? HeadingText { get; init; }

    public string? BodyText { get; init; }

    public string? Link { get; init; }

    public string? LinkHover { get; init; }

    public string? MutedText { get; init; }

    public string? BottomBarBackground { get; init; }

    public string? BottomBarText { get; init; }

    public string? NewsletterBackground { get; init; }

    public string? NewsletterButtonStyleId { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty =>
        Background is null && HeadingText is null && BodyText is null && Link is null
        && LinkHover is null && MutedText is null && BottomBarBackground is null
        && BottomBarText is null && NewsletterBackground is null && NewsletterButtonStyleId is null;

    public RecipeFooterAppearance Normalize() => new()
    {
        Background = RecipeHeaderAppearance.TokenOrSpecial(Background, "transparent", "inherit"),
        HeadingText = RecipeHeaderAppearance.ColorToken(HeadingText),
        BodyText = RecipeHeaderAppearance.ColorToken(BodyText),
        Link = RecipeHeaderAppearance.ColorToken(Link),
        LinkHover = RecipeHeaderAppearance.ColorToken(LinkHover),
        MutedText = RecipeHeaderAppearance.ColorToken(MutedText),
        BottomBarBackground = RecipeHeaderAppearance.ColorToken(BottomBarBackground),
        BottomBarText = RecipeHeaderAppearance.ColorToken(BottomBarText),
        NewsletterBackground = RecipeHeaderAppearance.ColorToken(NewsletterBackground),
        NewsletterButtonStyleId = RecipeHeaderAppearance.StyleId(NewsletterButtonStyleId),
    };
}

/// <summary>A theme colour the header and footer text fields offer, with its value in this theme.</summary>
public sealed record ThemeColorChoice(string Id, string Name, string Value);

/// <summary>The theme colours offered for header and footer text (besides scheme text colours and hex).</summary>
public static class ThemeColorChoices
{
    public static IReadOnlyList<(string Id, string Name)> All { get; } =
    [
        ("color.text.primary", "Text"),
        ("color.text.heading", "Headings"),
        ("color.text.muted", "Muted text"),
        ("color.text.link", "Links"),
        ("color.primary", "Main colour"),
        ("color.secondary", "Second colour"),
        ("color.accent", "Accent"),
        ("color.text.inverse", "Light text"),
    ];

    /// <summary>Theme Designer colour fields and the token their "Auto" value resolves to.</summary>
    public static IReadOnlyDictionary<string, string> AutoTokens { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["secondary"] = "color.secondary",
        ["accent"] = "color.accent",
        ["primaryHover"] = "color.primary-hover",
        ["heading"] = "color.text.heading",
        ["text"] = "color.text.primary",
        ["linkHover"] = "color.text.link-hover",
        ["dark"] = "color.surface.inverse",
    };

    /// <summary>What each optional colour field is when left on Auto (field → hex).</summary>
    public static IReadOnlyDictionary<string, string> ResolveAuto(IReadOnlyDictionary<string, string> tokens) =>
        AutoTokens.Where(a => tokens.TryGetValue(a.Value, out string? v) && ColorMath.Normalize(v) is not null)
            .ToDictionary(a => a.Key, a => ColorMath.Normalize(tokens[a.Value])!, StringComparer.Ordinal);

    /// <summary>The choices with their resolved values (a token that is not a plain colour is left out).</summary>
    public static IReadOnlyList<ThemeColorChoice> Resolve(IReadOnlyDictionary<string, string> tokens) =>
        All.Select(c => tokens.TryGetValue(c.Id, out string? v) && ColorMath.Normalize(v) is { } hex ? new ThemeColorChoice(c.Id, c.Name, hex) : null)
            .OfType<ThemeColorChoice>()
            .ToList();
}

/// <summary>
/// The CSS of a theme's header and footer appearance. A colour scheme picked for a surface (bar, dropdown,
/// sticky bar, footer, bottom bar, newsletter) paints its background and, unless a text colour is chosen too,
/// its readable text colour. Text fields take a scheme's text, a theme colour token or a hex colour. Values a
/// Header, Menu or Footer node sets on the component itself still win (they are declared closer to the element).
/// </summary>
public static class ChromeAppearanceCss
{
    private const string White = "brightness(0) invert(1)";
    private const string Black = "brightness(0)";

    public static string Css(
        RecipeHeaderAppearance? header,
        RecipeFooterAppearance? footer,
        string? themeId = null,
        IReadOnlyList<ResolvedColorScheme>? schemes = null,
        RecipeButtons? buttons = null)
    {
        string root = themeId is null ? "[data-umbfy-theme]" : "[data-umbfy-theme=\"" + themeId + "\"]";
        System.Text.StringBuilder css = new();
        if (header is not null && !header.IsEmpty)
        {
            AppendHeader(css, root, header, buttons);
        }

        if (footer is not null && !footer.IsEmpty)
        {
            AppendFooter(css, root, footer, schemes, buttons);
        }

        return css.ToString();
    }

    private static void AppendHeader(System.Text.StringBuilder css, string root, RecipeHeaderAppearance h, RecipeButtons? buttons)
    {
        string? dropdownText = ResolveColor(h.DropdownText) ?? SchemeText(h.DropdownBackground);
        string? stickyBg = ResolveSurface(h.StickyBackground);
        string? stickyText = ResolveColor(h.StickyNavText) ?? SchemeText(h.StickyBackground);
        string? logo = h.LogoVariant switch { "light" => White, "dark" => Black, _ => null };

        css.Append(root).Append('{');
        AppendVar(css, "--umbfy-header-bg", ResolveBg(h.Background));
        AppendVar(css, "--umbfy-header-fg", SchemeText(h.Background));
        AppendVar(css, "--umbfy-header-nav", ResolveColor(h.NavText));
        AppendVar(css, "--umbfy-header-nav-hover", ResolveColor(h.NavHover));
        AppendVar(css, "--umbfy-header-nav-active", ResolveColor(h.NavActive));
        AppendVar(css, "--umbfy-header-dropdown-bg", ResolveSurface(h.DropdownBackground));
        AppendVar(css, "--umbfy-header-dropdown-text", dropdownText);
        AppendVar(css, "--umbfy-header-dropdown-hover-text", dropdownText);
        AppendVar(css, "--umbfy-header-sticky-bg", stickyBg);
        AppendVar(css, "--umbfy-header-sticky-nav", stickyText);
        AppendVar(css, "--umbfy-header-logo-filter", logo);
        css.Append("}\n");

        string? hoverBg = ResolveSurface(h.DropdownHoverBackground)
            ?? (ColorSchemes.IsValidId(h.DropdownBackground) ? "var(" + ColorSchemes.Var(h.DropdownBackground!, "hover") + ")" : null);
        if (hoverBg is not null)
        {
            css.Append(root).Append(" :where(.umbfy-header__inner,.umbfy-header-menu)>.umbfy-nav .umbfy-nav__children .umbfy-nav__link:hover{background:")
                .Append(hoverBg).Append("}\n");
        }

        // A sticky header that is not transparent over the hero takes the sticky colours once the page scrolls.
        if (stickyBg is not null || stickyText is not null)
        {
            css.Append(root).Append(" .umbfy-component--header.umbfy-header--sticky.umbfy-header--stuck:not(.umbfy-header--transparent):not(.umbfy-component--variant-floating){");
            AppendVar(css, "--umbfy-header-bg", stickyBg);
            AppendVar(css, "--umbfy-header-fg", stickyText);
            AppendVar(css, "--umbfy-header-nav", stickyText);
            css.Append("}\n");
        }

        // Header button look: restyles header buttons on the Primary look; a button set to another look keeps it.
        if (ButtonStyleCatalog.Find(h.CtaButtonStyleId, buttons) is { } cta)
        {
            ButtonStyleCatalog.AppendButtonBlock(css, root + " .umbfy-component--header .umbfy-btn.umbfy-btn--primary:not([class*=\"umbfy-btn--umbfy-b\"])", cta);
        }
    }

    private static void AppendFooter(
        System.Text.StringBuilder css,
        string root,
        RecipeFooterAppearance f,
        IReadOnlyList<ResolvedColorScheme>? schemes,
        RecipeButtons? buttons)
    {
        // Whether the theme's footer background is light: the logo then keeps its colours (a light "Logo for
        // Dark Backgrounds" turns dark) and the divider uses the surface border.
        bool? light = f.Background switch
        {
            null => null,
            "transparent" or "inherit" => true,
            _ when schemes?.FirstOrDefault(s => s.Id == f.Background) is { } scheme => !scheme.IsDark,
            _ when f.Background.StartsWith('#') => !ColorMath.IsDark(f.Background),
            _ => null,
        };
        string? text = SchemeText(f.Background) ?? (light == true ? "var(--umbfy-color-text-primary,#0f172a)" : null);

        css.Append(root).Append('{');
        AppendVar(css, "--umbfy-footer-bg", ResolveBg(f.Background));
        AppendVar(css, "--umbfy-footer-fg", text);
        if (light is { } isLight)
        {
            AppendVar(css, "--umbfy-footer-logo-filter", isLight ? "none" : White);
            AppendVar(css, "--umbfy-footer-alt-logo-filter", isLight ? Black : "none");
            AppendVar(css, "--umbfy-footer-divider", "1px solid " + (ColorSchemes.IsValidId(f.Background) && f.Background is not ("transparent" or "inherit")
                ? "var(" + ColorSchemes.Var(f.Background!, "border") + ")"
                : isLight ? "var(--umbfy-color-border-subtle,#e2e8f0)" : "rgba(255,255,255,.15)"));
        }

        AppendVar(css, "--umbfy-footer-heading", ResolveColor(f.HeadingText));
        AppendVar(css, "--umbfy-footer-text", ResolveColor(f.BodyText));
        AppendVar(css, "--umbfy-footer-link", ResolveColor(f.Link));
        AppendVar(css, "--umbfy-footer-link-hover", ResolveColor(f.LinkHover));
        AppendVar(css, "--umbfy-footer-muted", ResolveColor(f.MutedText));
        AppendVar(css, "--umbfy-footer-bottom-bg", ResolveSurface(f.BottomBarBackground));
        AppendVar(css, "--umbfy-footer-bottom-text", ResolveColor(f.BottomBarText) ?? SchemeText(f.BottomBarBackground));
        css.Append("}\n");

        const string Newsletter = " .umbfy-component--footer :is(.umbfy-footer__newsletter,.umbfy-newsletter--footer):not(.umbfy-footer__newsletter .umbfy-newsletter--footer)";
        if (ResolveSurface(f.NewsletterBackground) is { } newsletterBg)
        {
            css.Append(root).Append(Newsletter).Append("{background:").Append(newsletterBg).Append(';');
            if (SchemeText(f.NewsletterBackground) is { } newsletterText)
            {
                css.Append("color:").Append(newsletterText).Append(';');
            }

            css.Append("padding:var(--umbfy-space-6,1.5rem);border-radius:var(--umbfy-radius-medium,.5rem)}\n");
        }

        if (ButtonStyleCatalog.Find(f.NewsletterButtonStyleId, buttons) is { } button)
        {
            ButtonStyleCatalog.AppendButtonBlock(css, root + Newsletter + " .umbfy-btn", button);
        }
    }

    private static void AppendVar(System.Text.StringBuilder css, string name, string? value)
    {
        if (value is not null)
        {
            css.Append(name).Append(':').Append(value).Append(';');
        }
    }

    /// <summary>The readable text colour of a scheme picked for a surface (null for anything else).</summary>
    private static string? SchemeText(string? surface) =>
        surface is not null and not ("transparent" or "solid" or "inherit") && ColorSchemes.IsValidId(surface)
            ? "var(" + ColorSchemes.Var(surface, "fg") + ")"
            : null;

    private static string? ResolveBg(string? value) => value switch
    {
        null => null,
        "transparent" => "transparent",
        "solid" => "var(--umbfy-color-surface-primary,#fff)",
        "inherit" => "inherit",
        _ => ResolveSurface(value),
    };

    /// <summary>A background: a scheme's background, a theme colour token or a hex colour.</summary>
    private static string? ResolveSurface(string? value) => value switch
    {
        null => null,
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "bg") + ")",
        _ => TokenOrHex(value),
    };

    /// <summary>A text colour: a scheme's text colour, a theme colour token or a hex colour.</summary>
    private static string? ResolveColor(string? value) => value switch
    {
        null => null,
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "fg") + ")",
        _ => TokenOrHex(value),
    };

    private static string? TokenOrHex(string value) =>
        value.StartsWith("color.", StringComparison.Ordinal) ? "var(--umbfy-" + value.Replace('.', '-') + ")"
        : value.StartsWith('#') ? value
        : null;
}
