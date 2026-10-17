namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>THEME-R06: Header appearance palette (layout stays in Header Designer).</summary>
public sealed class RecipeHeaderAppearance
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

    internal static string? ColorToken(string? value)
    {
        string? v = (value ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(v))
        {
            return null;
        }

        return ColorSchemes.IsValidId(v) || v.StartsWith("color.", StringComparison.Ordinal) || v.StartsWith("#", StringComparison.Ordinal)
            ? v[..Math.Min(v.Length, 64)]
            : null;
    }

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

/// <summary>Emits CSS variables for header/footer appearance onto scoped theme root.</summary>
public static class ChromeAppearanceCss
{
    public static string Css(RecipeHeaderAppearance? header, RecipeFooterAppearance? footer)
    {
        System.Text.StringBuilder css = new();
        if (header is not null && !header.IsEmpty)
        {
            css.Append("[data-umbfy-theme]{");
            AppendVar(css, "--umbfy-header-bg", ResolveBg(header.Background));
            AppendVar(css, "--umbfy-header-nav", ResolveColor(header.NavText));
            AppendVar(css, "--umbfy-header-nav-hover", ResolveColor(header.NavHover));
            AppendVar(css, "--umbfy-header-nav-active", ResolveColor(header.NavActive));
            AppendVar(css, "--umbfy-header-dropdown-bg", ResolveColor(header.DropdownBackground));
            AppendVar(css, "--umbfy-header-dropdown-text", ResolveColor(header.DropdownText));
            AppendVar(css, "--umbfy-header-dropdown-hover-bg", ResolveColor(header.DropdownHoverBackground));
            AppendVar(css, "--umbfy-header-sticky-bg", ResolveColor(header.StickyBackground));
            AppendVar(css, "--umbfy-header-sticky-nav", ResolveColor(header.StickyNavText));
            css.Append("}\n");
        }

        if (footer is not null && !footer.IsEmpty)
        {
            css.Append("[data-umbfy-theme]{");
            AppendVar(css, "--umbfy-footer-bg", ResolveBg(footer.Background));
            AppendVar(css, "--umbfy-footer-heading", ResolveColor(footer.HeadingText));
            AppendVar(css, "--umbfy-footer-text", ResolveColor(footer.BodyText));
            AppendVar(css, "--umbfy-footer-link", ResolveColor(footer.Link));
            AppendVar(css, "--umbfy-footer-link-hover", ResolveColor(footer.LinkHover));
            AppendVar(css, "--umbfy-footer-muted", ResolveColor(footer.MutedText));
            AppendVar(css, "--umbfy-footer-bottom-bg", ResolveColor(footer.BottomBarBackground));
            AppendVar(css, "--umbfy-footer-bottom-text", ResolveColor(footer.BottomBarText));
            AppendVar(css, "--umbfy-footer-newsletter-bg", ResolveColor(footer.NewsletterBackground));
            css.Append("}\n");
        }

        return css.ToString();
    }

    private static void AppendVar(System.Text.StringBuilder css, string name, string? value)
    {
        if (value is not null)
        {
            css.Append(name).Append(':').Append(value).Append(';');
        }
    }

    private static string? ResolveBg(string? value) => value switch
    {
        null => null,
        "transparent" => "transparent",
        "solid" => "var(--umbfy-color-surface-primary,#fff)",
        "inherit" => "inherit",
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "bg") + ")",
        _ when value.StartsWith('#') => value,
        _ => null,
    };

    private static string? ResolveColor(string? value) => value switch
    {
        null => null,
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "fg") + ")",
        _ when value.StartsWith("color.", StringComparison.Ordinal) => "var(--umbfy-" + value.Replace('.', '-') + ")",
        _ when value.StartsWith('#') => value,
        _ => null,
    };
}
