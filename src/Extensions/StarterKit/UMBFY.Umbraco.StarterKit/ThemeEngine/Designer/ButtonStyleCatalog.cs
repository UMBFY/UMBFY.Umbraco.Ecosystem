using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A button style as the pickers list it.</summary>
public sealed record DesignButtonStyle(
    string Id,
    string Name,
    bool BuiltIn,
    string Base,
    string? Scheme,
    bool IsDefault = false,
    DesignButtonPreview? Preview = null);

/// <summary>
/// V1 issue #434: a button style's colours resolved to real CSS values, resting and on hover, so a picker can
/// draw the button as it will render instead of deriving a swatch from the scheme id. <c>null</c> on a value
/// means the button keeps whatever its kind and colour scheme already give it.
/// </summary>
public sealed record DesignButtonPreview(
    string? Background = null,
    string? Text = null,
    string? Border = null,
    string? HoverBackground = null,
    string? HoverText = null,
    string? HoverBorder = null);

/// <summary>A Button Style defined in a theme.</summary>
public sealed record RecipeButtonStyle
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary><c>solid</c>, <c>outline</c>, <c>ghost</c> or <c>link</c>.</summary>
    public string Base { get; init; } = "solid";

    /// <summary>Colour scheme of a solid button (its fill and label) and the hover fill of the others.</summary>
    public string Scheme { get; init; } = "brand";

    /// <summary><c>square</c>, <c>rounded</c> or <c>pill</c> (null follows the theme).</summary>
    public string? Shape { get; init; }

    /// <summary><c>compact</c>, <c>normal</c> or <c>roomy</c> padding (null follows the theme).</summary>
    public string? Size { get; init; }

    /// <summary><c>normal</c> or <c>uppercase</c> (null follows the theme).</summary>
    public string? Case { get; init; }

    /// <summary><c>regular</c>, <c>semibold</c> or <c>bold</c> (null follows the theme).</summary>
    public string? Weight { get; init; }

    /// <summary>
    /// V1 issue #433: the style's own colours, overriding what its kind and colour scheme derive. Each is a theme
    /// colour token (<c>color.primary</c>), a colour scheme id or a hex colour; anything else is dropped, so a
    /// value can never break out of the generated CSS. <c>null</c> inherits the Base Button, then the derived
    /// colour, which is what a button without its own colours has always used.
    /// </summary>
    public string? TextColor { get; init; }

    /// <inheritdoc cref="TextColor" />
    public string? BackgroundColor { get; init; }

    /// <inheritdoc cref="TextColor" />
    public string? BorderColor { get; init; }

    /// <summary>Label colour on hover, on keyboard focus and while pressed, so the three never disagree.</summary>
    public string? HoverTextColor { get; init; }

    /// <inheritdoc cref="HoverTextColor" />
    public string? HoverBackgroundColor { get; init; }

    /// <inheritdoc cref="HoverTextColor" />
    public string? HoverBorderColor { get; init; }

    /// <summary>
    /// What the button does under the pointer or keyboard focus, beside changing colour: <c>none</c>,
    /// <c>lift</c>, <c>grow</c>, <c>sheen</c> or <c>press</c>. The motion is the shipped stylesheet's own
    /// (ADR-0015: no second animation engine), and every one of them is dropped under
    /// <c>prefers-reduced-motion: reduce</c>, so a person who asked their system for less motion gets the
    /// colour change alone.
    /// </summary>
    public string? HoverEffect { get; init; }

    /// <summary>
    /// V1 issue #434: a gradient fill, as a pair. Each end takes the same values as
    /// <see cref="BackgroundColor" />; the pair is kept only when both ends are valid, so a half-set gradient
    /// can never leave a button with no fill. Set, it overrides <see cref="BackgroundColor" />.
    /// </summary>
    public string? GradientFrom { get; init; }

    /// <inheritdoc cref="GradientFrom" />
    public string? GradientTo { get; init; }

    /// <summary>Linear gradient angle in degrees, 0-360 (default 135).</summary>
    public int? GradientAngle { get; init; }

    /// <summary>The gradient on hover, on keyboard focus and while pressed; a pair, like the resting one.</summary>
    public string? HoverGradientFrom { get; init; }

    /// <inheritdoc cref="HoverGradientFrom" />
    public string? HoverGradientTo { get; init; }

    /// <summary><c>none</c>, <c>thin</c>, <c>medium</c> or <c>thick</c> (null follows the theme).</summary>
    public string? BorderWidth { get; init; }

    /// <summary>
    /// V1 issue #433: which of the theme's two font families the label uses, <c>heading</c> or <c>body</c>.
    /// <c>null</c> inherits the Base Button, then whatever the button inherits from the page, which is what a
    /// button has always used.
    /// </summary>
    public string? Font { get; init; }

    /// <summary><c>tight</c>, <c>normal</c>, <c>wide</c> or <c>wider</c> label tracking (null follows the theme).</summary>
    public string? LetterSpacing { get; init; }

    /// <summary><c>small</c>, <c>normal</c> or <c>large</c> icon next to the label (null keeps the shipped size).</summary>
    public string? IconSize { get; init; }

    /// <summary><c>tight</c>, <c>normal</c> or <c>wide</c> space between icon and label (null follows the theme).</summary>
    public string? IconGap { get; init; }

    /// <summary>
    /// V1 issue #433: padding on a small screen, overriding <see cref="Size" /> there. <c>null</c> keeps the
    /// button looking on mobile the way it looks everywhere else, which is what every style did before.
    /// </summary>
    public string? MobileSize { get; init; }

    /// <summary><c>auto</c> or <c>full</c> width on a small screen (null keeps the width it already had).</summary>
    public string? MobileWidth { get; init; }

    public RecipeButtonStyle NormalizeFields()
    {
        string scheme = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();

        // A gradient is a pair or nothing: a single end would leave the button with no fill at all.
        string? from = RecipeHeaderAppearance.ColorToken(GradientFrom);
        string? to = RecipeHeaderAppearance.ColorToken(GradientTo);
        if (from is null || to is null)
        {
            from = null;
            to = null;
        }

        string? hoverFrom = RecipeHeaderAppearance.ColorToken(HoverGradientFrom);
        string? hoverTo = RecipeHeaderAppearance.ColorToken(HoverGradientTo);
        if (hoverFrom is null || hoverTo is null)
        {
            hoverFrom = null;
            hoverTo = null;
        }

        return this with
        {
            Id = id,
            Name = name.Length == 0
                // 0.105: an unnamed style used to be listed under its internal id ("umbfy-btn-7ce7…").
                ? (id == StyleRegistry.ButtonDefaultId ? ButtonStyleCatalog.DefaultName : ButtonStyleCatalog.UnnamedName)
                : name[..Math.Min(name.Length, 40)],
            Base = ThemeRecipe.OneOf(Base, "solid", "solid", "outline", "ghost", "link"),
            Scheme = ColorSchemes.IsValidId(scheme) ? scheme : "brand",
            Shape = ThemeRecipe.Optional(Shape, "square", "rounded", "pill"),
            Size = ThemeRecipe.Optional(Size, "compact", "normal", "roomy"),
            Case = ThemeRecipe.Optional(Case, "normal", "uppercase"),
            Weight = ThemeRecipe.Optional(Weight, "regular", "semibold", "bold"),
            BorderWidth = ThemeRecipe.Optional(BorderWidth, "none", "thin", "medium", "thick"),
            Font = ThemeRecipe.Optional(Font, "heading", "body"),
            LetterSpacing = ThemeRecipe.Optional(LetterSpacing, "tight", "normal", "wide", "wider"),
            IconSize = ThemeRecipe.Optional(IconSize, "small", "normal", "large"),
            IconGap = ThemeRecipe.Optional(IconGap, "tight", "normal", "wide"),
            MobileSize = ThemeRecipe.Optional(MobileSize, "compact", "normal", "roomy"),
            MobileWidth = ThemeRecipe.Optional(MobileWidth, "auto", "full"),
            TextColor = RecipeHeaderAppearance.ColorToken(TextColor),
            BackgroundColor = RecipeHeaderAppearance.ColorToken(BackgroundColor),
            BorderColor = RecipeHeaderAppearance.ColorToken(BorderColor),
            HoverTextColor = RecipeHeaderAppearance.ColorToken(HoverTextColor),
            HoverBackgroundColor = RecipeHeaderAppearance.ColorToken(HoverBackgroundColor),
            HoverBorderColor = RecipeHeaderAppearance.ColorToken(HoverBorderColor),
            HoverEffect = ThemeRecipe.Optional(HoverEffect, "none", "lift", "grow", "sheen", "press"),
            GradientFrom = from,
            GradientTo = to,
            GradientAngle = GradientAngle is { } angle && from is not null && to is not null
                ? Math.Clamp(angle, 0, 360)
                : null,
            HoverGradientFrom = hoverFrom,
            HoverGradientTo = hoverTo,
        };
    }
}

/// <summary>Button Style registry: default + sequential customs (<c>umbfy-btn-N</c>) with monotonic <see cref="NextId"/>.</summary>
public sealed class RecipeButtons
{
    public List<RecipeButtonStyle>? Styles { get; init; }

    /// <summary>Next sequential number to allocate for <c>umbfy-btn-N</c> (never decreases / reuses).</summary>
    public int NextId { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeButtons Normalize()
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        List<RecipeButtonStyle> list = [];
        int next = Math.Max(1, NextId);

        foreach (RecipeButtonStyle? raw in Styles ?? [])
        {
            if (raw is null)
            {
                continue;
            }

            RecipeButtonStyle fields = raw.NormalizeFields();
            string candidate = fields.Id;
            bool isDefault = candidate == StyleRegistry.ButtonDefaultId;
            bool isSequential = StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.ButtonPrefix) is not null;
            bool isLegacySlug = ColorSchemes.IsValidId(candidate)
                && !isDefault
                && !ButtonStyleCatalog.IsBuiltIn(candidate);

            // A style from the theme's native collection carries the entry's own key (THEME-R04).
            bool isKeyDerived = !isDefault && !isSequential && StyleRegistry.IsButtonId(candidate);

            // Keep legacy slug IDs (content compat); styles from the native collection use the entry key, and
            // ones a pre-collection registry allocated use umbfy-btn-N.
            if (!isDefault && !isSequential && !isLegacySlug && !isKeyDerived)
            {
                continue;
            }

            if (taken.Contains(candidate) || list.Any(s => s.Id == candidate))
            {
                continue;
            }

            taken.Add(candidate);
            if (StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.ButtonPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }

            list.Add(fields);
        }

        if (list.All(s => s.Id != StyleRegistry.ButtonDefaultId))
        {
            list.Insert(0, ButtonStyleCatalog.CreateDefault());
            taken.Add(StyleRegistry.ButtonDefaultId);
        }

        if (list.Count > StyleRegistry.SoftMaxStyles)
        {
            RecipeButtonStyle def = list.First(s => s.Id == StyleRegistry.ButtonDefaultId);
            list = [def, .. list.Where(s => s.Id != StyleRegistry.ButtonDefaultId).Take(StyleRegistry.SoftMaxStyles - 1)];
        }

        foreach (RecipeButtonStyle s in list)
        {
            if (StyleRegistry.ParseSequentialNumber(s.Id, StyleRegistry.ButtonPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }
        }

        return new RecipeButtons { Styles = list, NextId = next };
    }
}

/// <summary>
/// Button styles a theme offers: built-in variants (compiled for every theme) plus the Button Style registry.
/// A custom style renders as <c>umbfy-btn umbfy-btn--primary umbfy-btn--{id}</c>.
/// </summary>
public static class ButtonStyleCatalog
{
    public const int MaxCustom = StyleRegistry.SoftMaxStyles;

    public const string DefaultId = StyleRegistry.ButtonDefaultId;

    public static IReadOnlyList<DesignButtonStyle> BuiltIn { get; } =
    [
        new(ButtonStylePreset.VariantPrimary, "Primary", true, "solid", "brand"),
        new(ButtonStylePreset.VariantSecondary, "Secondary", true, "solid", "soft"),
        new(ButtonStylePreset.VariantOutline, "Outline", true, "outline", null),
        new(ButtonStylePreset.VariantGhost, "Ghost", true, "ghost", null),
        new(ButtonStylePreset.VariantText, "Text link", true, "link", null),
        new(ButtonStylePreset.VariantDestructive, "Destructive", true, "solid", "error"),
    ];

    /// <summary>Name of the permanent Base Button, as the pickers and the docs call it.</summary>
    public const string DefaultName = "Base Button";

    /// <summary>What a style the editor left unnamed is called in the pickers (0.105).</summary>
    public const string UnnamedName = "Unnamed button style";

    public static RecipeButtonStyle CreateDefault() => new()
    {
        Id = DefaultId,
        Name = DefaultName,
        Base = "solid",
        Scheme = "brand",
    };

    public static bool IsBuiltIn(string? id) => id is not null && BuiltIn.Any(b => b.Id == id);

    /// <summary>
    /// Whether a style declares any value at all. The Base Button is stored only once the theme has edited it, so
    /// a theme that never touched the Buttons tab keeps the registry, and the CSS, it already had (issue #433).
    /// </summary>
    internal static bool DeclaresAnything(RecipeButtonStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        return !string.IsNullOrEmpty(style.Base)
            || !string.IsNullOrEmpty(style.Scheme)
            || style.BorderWidth is not null
            || style.TextColor is not null
            || style.BackgroundColor is not null
            || style.BorderColor is not null
            || style.HoverTextColor is not null
            || style.HoverBackgroundColor is not null
            || style.HoverBorderColor is not null
            || style.HoverEffect is not null
            || style.GradientFrom is not null
            || style.GradientTo is not null
            || style.HoverGradientFrom is not null
            || style.HoverGradientTo is not null
            || style.Shape is not null
            || style.Size is not null
            || style.Case is not null
            || style.Weight is not null
            || style.Font is not null
            || style.LetterSpacing is not null
            || style.IconSize is not null
            || style.IconGap is not null
            || style.MobileSize is not null
            || style.MobileWidth is not null;
    }

    /// <summary>
    /// Every button style a theme offers: the built-in variants, the permanent Base Button, and the theme's own
    /// registry. The Base Button is supplied here when the registry does not hold it, so it is always pickable
    /// without a theme having to store it (THEME-R04).
    /// </summary>
    public static IReadOnlyList<DesignButtonStyle> For(
        ThemeRecipe recipe,
        IReadOnlyDictionary<string, string>? tokens = null,
        IReadOnlyList<ResolvedColorScheme>? schemes = null)
    {
        IReadOnlyList<RecipeButtonStyle> styles = recipe.Buttons?.Styles ?? [];
        bool hasBase = styles.Any(s => s.Id == DefaultId);
        RecipeButtonStyle @base = styles.FirstOrDefault(s => s.Id == DefaultId) ?? CreateDefault();

        return
        [
            .. BuiltIn,
            .. hasBase ? [] : new[] { Describe(@base, Preview(@base, tokens, schemes)) },
            .. styles.Select(s => Describe(s, Preview(s, tokens, schemes))),
        ];
    }

    /// <summary>
    /// One style's colours as CSS, for a preview: its own where it sets them, otherwise what its kind and colour
    /// scheme derive. Null when the caller passed no palette to resolve against.
    /// </summary>
    private static DesignButtonPreview? Preview(
        RecipeButtonStyle style,
        IReadOnlyDictionary<string, string>? tokens,
        IReadOnlyList<ResolvedColorScheme>? schemes)
    {
        if (tokens is null && schemes is null)
        {
            return null;
        }

        ResolvedColorScheme? scheme =
            schemes?.FirstOrDefault(sc => string.Equals(sc.Id, style.Scheme, StringComparison.Ordinal));

        string? Paint(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            if (ColorSchemes.IsValidId(value))
            {
                return schemes?.FirstOrDefault(sc => string.Equals(sc.Id, value, StringComparison.Ordinal))
                    ?.Background;
            }

            if (value.StartsWith("color.", StringComparison.Ordinal))
            {
                return tokens is not null
                    && tokens.TryGetValue(value, out string? token)
                    && !string.IsNullOrWhiteSpace(token)
                        ? token
                        : null;
            }

            return value.StartsWith('#') ? value : null;
        }

        string? Fill(string? from, string? to, string? flat)
        {
            if (Paint(from) is { } start && Paint(to) is { } end)
            {
                return FormattableString.Invariant(
                    $"linear-gradient({style.GradientAngle ?? 135}deg,{start},{end})");
            }

            return Paint(flat);
        }

        bool solid = style.Base == "solid";

        return new DesignButtonPreview(
            Fill(style.GradientFrom, style.GradientTo, style.BackgroundColor)
                ?? (solid ? scheme?.Background : "transparent"),
            Paint(style.TextColor) ?? (solid ? scheme?.Foreground : scheme?.Background),
            Paint(style.BorderColor) ?? (solid ? Paint(style.BackgroundColor) : null)
                ?? (style.Base is "ghost" or "link" ? "transparent" : scheme?.Background),
            Fill(style.HoverGradientFrom, style.HoverGradientTo, style.HoverBackgroundColor)
                ?? (solid ? scheme?.Hover : scheme?.Background),
            Paint(style.HoverTextColor) ?? (solid ? scheme?.Foreground : scheme?.Foreground),
            Paint(style.HoverBorderColor) ?? (solid ? Paint(style.HoverBackgroundColor) : null)
                ?? (style.Base == "link" ? "transparent" : scheme?.Background));
    }

    private static DesignButtonStyle Describe(RecipeButtonStyle s, DesignButtonPreview? preview = null) =>
        new(s.Id, s.Name, BuiltIn: s.Id == DefaultId, s.Base, s.Scheme, IsDefault: s.Id == DefaultId, preview);

    /// <summary>The CSS of a theme's Button Style registry.</summary>
    public static string Css(RecipeButtons? buttons)
    {
        StringBuilder css = new();
        foreach (RecipeButtonStyle s in buttons?.Styles ?? [])
        {
            AppendButtonBlock(css, ".umbfy-btn.umbfy-btn--" + s.Id, s);
        }

        return css.ToString();
    }

    /// <summary>
    /// A theme's button style by id: a registry style, or a built-in variant expressed as one (used where the
    /// theme restyles buttons it does not render itself, e.g. the header and newsletter buttons).
    /// </summary>
    internal static RecipeButtonStyle? Find(string? id, RecipeButtons? buttons)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        if (buttons?.Styles?.FirstOrDefault(s => s.Id == id) is { } custom)
        {
            return custom;
        }

        if (id == DefaultId)
        {
            return CreateDefault();
        }

        return BuiltIn.FirstOrDefault(b => b.Id == id) is { } builtIn
            ? new RecipeButtonStyle { Id = id, Name = builtIn.Name, Base = builtIn.Base, Scheme = builtIn.Scheme ?? "brand" }
            : null;
    }

    internal static void AppendButtonBlock(StringBuilder css, string sel, RecipeButtonStyle s)
    {
        string bg = "var(" + ColorSchemes.Var(s.Scheme, "bg") + ")";
        string fg = "var(" + ColorSchemes.Var(s.Scheme, "fg") + ")";
        string hover = "var(" + ColorSchemes.Var(s.Scheme, "hover") + ")";
        css.Append(sel).Append('{');
        switch (s.Base)
        {
            case "solid":
                css.Append("background:").Append(bg).Append(";color:").Append(fg).Append(";border-color:").Append(bg).Append(';');
                break;
            case "outline":
                css.Append("background:transparent;color:var(--umbfy-color-text-link);border-color:currentColor;");
                break;
            case "ghost":
                css.Append("background:transparent;color:var(--umbfy-color-text-link);border-color:transparent;");
                break;
            default:
                css.Append("background:transparent;color:var(--umbfy-color-text-link);border-color:transparent;padding-inline:0;text-decoration:underline;text-underline-offset:.2em;");
                break;
        }

        css.Append(s.Shape switch
        {
            "square" => "border-radius:0;",
            "pill" => "border-radius:9999px;",
            "rounded" => "border-radius:var(--umbfy-radius-medium,.5rem);",
            _ => string.Empty,
        });
        css.Append(s.Size switch
        {
            "compact" when s.Base != "link" => "padding:.5em 1em;",
            "roomy" when s.Base != "link" => "padding:.9em 1.8em;",
            _ => string.Empty,
        });
        css.Append(s.Case switch { "uppercase" => "text-transform:uppercase;letter-spacing:.04em;", "normal" => "text-transform:none;", _ => string.Empty });
        css.Append(s.Weight switch { "regular" => "font-weight:400;", "semibold" => "font-weight:600;", "bold" => "font-weight:700;", _ => string.Empty });
        css.Append(s.Font switch
        {
            "heading" => "font-family:var(--umbfy-font-family-heading, inherit);",
            "body" => "font-family:var(--umbfy-font-family-body, inherit);",
            _ => string.Empty,
        });

        // After the case switch above, which gives uppercase labels their own tracking, so an explicit value wins.
        css.Append(s.LetterSpacing switch
        {
            "tight" => "letter-spacing:-.01em;",
            "normal" => "letter-spacing:normal;",
            "wide" => "letter-spacing:.04em;",
            "wider" => "letter-spacing:.1em;",
            _ => string.Empty,
        });
        css.Append(s.IconGap switch
        {
            "tight" => "gap:var(--umbfy-space-1, .25rem);",
            "normal" => "gap:var(--umbfy-space-2, .5rem);",
            "wide" => "gap:var(--umbfy-space-3, .75rem);",
            _ => string.Empty,
        });
        css.Append(s.BorderWidth switch
        {
            "none" => "border-width:0;",
            "thin" => "border-width:1px;",
            "medium" => "border-width:2px;",
            "thick" => "border-width:4px;",
            _ => string.Empty,
        });

        // The style's own colours come last, so they override whatever its kind and colour scheme derived above
        // (V1 issue #433). Each was validated on the way into the recipe, so none can be arbitrary CSS.
        Declare(css, "background", Color(s.BackgroundColor));
        Declare(css, "background", Gradient(s.GradientFrom, s.GradientTo, s.GradientAngle));
        Declare(css, "color", Color(s.TextColor));
        // A solid button with a fill of its own and no border colour of its own is edged in its fill, not in the
        // colour scheme's: a navy Base Button on a blue theme otherwise shows a thin blue outline.
        Declare(css, "border-color", Color(s.BorderColor) ?? (s.Base == "solid" ? Color(s.BackgroundColor) : null));
        css.Append("}\n");

        // The shipped stylesheet sets the icon size on the icon itself, so the style's own size has to reach it
        // there rather than through the button (V1 issue #433).
        string? icon = s.IconSize switch
        {
            "small" => ".9em",
            "normal" => "1.1em",
            "large" => "1.4em",
            _ => null,
        };
        if (icon is not null)
        {
            css.Append(sel).Append(" .umbfy-btn__icon{--umbfy-icon-size:").Append(icon).Append("}\n");
        }

        AppendMobile(css, sel, s);

        css.Append(sel).Append(":hover{");
        css.Append(s.Base == "link"
            ? "color:var(--umbfy-color-text-link-hover,var(--umbfy-color-text-link));"
            : "background:" + (s.Base == "solid" ? hover : bg) + ";color:" + fg + ";border-color:" + (s.Base == "solid" ? hover : bg) + ";");
        // 0.105: a solid style with a fill of its own and no hover colour darkens its own fill on hover, rather
        // than jumping to its colour scheme's hover colour. A style without its own fill compiles as before.
        if (s.Base == "solid" && s.HoverBackgroundColor is null && s.HoverGradientFrom is null
            && Color(s.BackgroundColor) is { } ownFill)
        {
            string darker = "color-mix(in srgb," + ownFill + " 86%,#000)";
            css.Append("background:").Append(darker).Append(";border-color:").Append(darker).Append(';');
        }

        Declare(css, "background", Color(s.HoverBackgroundColor));
        Declare(css, "background", Gradient(s.HoverGradientFrom, s.HoverGradientTo, s.GradientAngle));
        Declare(css, "color", Color(s.HoverTextColor));
        Declare(css, "border-color", Color(s.HoverBorderColor) ?? (s.Base == "solid" ? Color(s.HoverBackgroundColor) : null));
        css.Append("}\n");

        // A style's own hover colours are also its keyboard-focus and pressed colours, so an editor cannot leave
        // focus looking like the resting state while hover changes (V1 issue #433). Only the style's own colours
        // go here: the derived hover above stays where it was, so a theme that sets none compiles the CSS it
        // already compiled, which the schema-1 CSS hash tests hold us to. Focus also keeps the global
        // :focus-visible ring, which is what makes focus visible on a style with no colours of its own.
        AppendHoverEffect(css, sel, s);

        StringBuilder states = new();
        Declare(states, "background", Color(s.HoverBackgroundColor));
        Declare(states, "background", Gradient(s.HoverGradientFrom, s.HoverGradientTo, s.GradientAngle));
        Declare(states, "color", Color(s.HoverTextColor));
        Declare(states, "border-color", Color(s.HoverBorderColor) ?? (s.Base == "solid" ? Color(s.HoverBackgroundColor) : null));
        if (states.Length > 0)
        {
            css.Append(sel).Append(":focus-visible,").Append(sel).Append(":active{")
                .Append(states).Append("}\n");
        }
    }

    /// <summary>
    /// What the style changes on a small screen (V1 issue #433), at the width the site stylesheet already
    /// switches at. A link button has no padding to change, the same exception the desktop padding makes.
    /// </summary>
    /// <summary>
    /// The style's hover motion. It is the shipped stylesheet's own transform and nothing else: no library, no
    /// script, no second animation engine (ADR-0015). Everything here sits inside
    /// <c>prefers-reduced-motion: no-preference</c>, so a person whose system asks for less motion keeps the
    /// colour change and loses the movement, which is the part that makes people ill.
    /// </summary>
    internal static void AppendHoverEffect(StringBuilder css, string sel, RecipeButtonStyle s)
    {
        if (s.HoverEffect is not { Length: > 0 } effect || effect == "none")
        {
            return;
        }

        css.Append("@media (prefers-reduced-motion: no-preference){");
        css.Append(sel).Append("{transition:transform .18s ease-out,box-shadow .18s ease-out,background .18s ease-out,color .18s ease-out,border-color .18s ease-out;}");

        switch (effect)
        {
            case "lift":
                css.Append(sel).Append(":hover,").Append(sel).Append(":focus-visible{transform:translateY(-2px);box-shadow:var(--umbfy-shadow-medium,0 8px 20px rgba(0,0,0,.16));}");
                css.Append(sel).Append(":active{transform:translateY(0);}");
                break;
            case "grow":
                css.Append(sel).Append(":hover,").Append(sel).Append(":focus-visible{transform:scale(1.04);}");
                css.Append(sel).Append(":active{transform:scale(.99);}");
                break;
            case "press":
                css.Append(sel).Append(":hover,").Append(sel).Append(":focus-visible{transform:translateY(1px);}");
                css.Append(sel).Append(":active{transform:translateY(2px);}");
                break;
            case "sheen":
                // The sheen is a gradient sweeping across the button under a clip, so it needs no extra element
                // in the markup and cannot escape the button's own box.
                css.Append(sel).Append("{position:relative;overflow:hidden;isolation:isolate;}");
                css.Append(sel).Append("::after{content:\"\";position:absolute;inset:0;z-index:-1;transform:translateX(-120%);")
                   .Append("background:linear-gradient(100deg,transparent 20%,rgba(255,255,255,.35) 50%,transparent 80%);")
                   .Append("transition:transform .55s ease-out;pointer-events:none;}");
                css.Append(sel).Append(":hover::after,").Append(sel).Append(":focus-visible::after{transform:translateX(120%);}");
                break;
        }

        css.AppendLine("}");
    }

    private static void AppendMobile(StringBuilder css, string sel, RecipeButtonStyle s)
    {
        StringBuilder body = new();
        if (s.Base != "link")
        {
            body.Append(s.MobileSize switch
            {
                "compact" => "padding:.5em 1em;",
                "normal" => "padding:.7em 1.4em;",
                "roomy" => "padding:.9em 1.8em;",
                _ => string.Empty,
            });
        }

        body.Append(s.MobileWidth switch
        {
            "full" => "width:100%;",
            "auto" => "width:auto;",
            _ => string.Empty,
        });

        if (body.Length > 0)
        {
            css.Append("@media (max-width:39.99rem){").Append(sel).Append('{').Append(body).Append("}}\n");
        }
    }

    private static void Declare(StringBuilder css, string property, string? value)
    {
        if (value is not null)
        {
            css.Append(property).Append(':').Append(value).Append(';');
        }
    }

    /// <summary>A validated gradient as CSS, or null when the style sets no complete pair.</summary>
    private static string? Gradient(string? from, string? to, int? angle) =>
        Color(from) is { } start && Color(to) is { } end
            ? FormattableString.Invariant($"linear-gradient({angle ?? 135}deg,{start},{end})")
            : null;

    /// <summary>A validated button colour as CSS: a scheme's background, a theme colour token or a hex colour.</summary>
    private static string? Color(string? value) => value switch
    {
        null => null,
        _ when ColorSchemes.IsValidId(value) => "var(" + ColorSchemes.Var(value, "bg") + ")",
        _ when value.StartsWith("color.", StringComparison.Ordinal) =>
            "var(--umbfy-" + value.Replace('.', '-') + ")",
        _ when value.StartsWith('#') => value,
        _ => null,
    };
}
