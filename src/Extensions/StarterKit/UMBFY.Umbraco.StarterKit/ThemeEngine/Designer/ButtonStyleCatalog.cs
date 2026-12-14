using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A button style as the pickers list it.</summary>
public sealed record DesignButtonStyle(string Id, string Name, bool BuiltIn, string Base, string? Scheme, bool IsDefault = false);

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

    public RecipeButtonStyle NormalizeFields()
    {
        string scheme = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        return this with
        {
            Id = id,
            Name = name.Length == 0
                ? (id == StyleRegistry.ButtonDefaultId ? ButtonStyleCatalog.DefaultName : id)
                : name[..Math.Min(name.Length, 40)],
            Base = ThemeRecipe.OneOf(Base, "solid", "solid", "outline", "ghost", "link"),
            Scheme = ColorSchemes.IsValidId(scheme) ? scheme : "brand",
            Shape = ThemeRecipe.Optional(Shape, "square", "rounded", "pill"),
            Size = ThemeRecipe.Optional(Size, "compact", "normal", "roomy"),
            Case = ThemeRecipe.Optional(Case, "normal", "uppercase"),
            Weight = ThemeRecipe.Optional(Weight, "regular", "semibold", "bold"),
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
            || style.Shape is not null
            || style.Size is not null
            || style.Case is not null
            || style.Weight is not null;
    }

    /// <summary>
    /// Every button style a theme offers: the built-in variants, the permanent Base Button, and the theme's own
    /// registry. The Base Button is supplied here when the registry does not hold it, so it is always pickable
    /// without a theme having to store it (THEME-R04).
    /// </summary>
    public static IReadOnlyList<DesignButtonStyle> For(ThemeRecipe recipe)
    {
        IReadOnlyList<RecipeButtonStyle> styles = recipe.Buttons?.Styles ?? [];
        bool hasBase = styles.Any(s => s.Id == DefaultId);

        return
        [
            .. BuiltIn,
            .. hasBase ? [] : new[] { Describe(CreateDefault()) },
            .. styles.Select(Describe),
        ];
    }

    private static DesignButtonStyle Describe(RecipeButtonStyle s) =>
        new(s.Id, s.Name, BuiltIn: s.Id == DefaultId, s.Base, s.Scheme, IsDefault: s.Id == DefaultId);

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
        css.Append("}\n");

        css.Append(sel).Append(":hover{");
        css.Append(s.Base == "link"
            ? "color:var(--umbfy-color-text-link-hover,var(--umbfy-color-text-link));"
            : "background:" + (s.Base == "solid" ? hover : bg) + ";color:" + fg + ";border-color:" + (s.Base == "solid" ? hover : bg) + ";");
        css.Append("}\n");
    }
}
