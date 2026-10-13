using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A button style as the pickers list it.</summary>
public sealed record DesignButtonStyle(string Id, string Name, bool BuiltIn, string Base, string? Scheme);

/// <summary>A button style defined in a theme (SK-08.12).</summary>
public sealed class RecipeButtonStyle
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

    public RecipeButtonStyle? Normalize()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        if (!ColorSchemes.IsValidId(id) || ButtonStyleCatalog.BuiltIn.Any(b => b.Id == id))
        {
            return null;
        }

        string scheme = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        return new RecipeButtonStyle
        {
            Id = id,
            Name = name.Length == 0 ? id : name[..Math.Min(name.Length, 40)],
            Base = ThemeRecipe.OneOf(Base, "solid", "solid", "outline", "ghost", "link"),
            Scheme = ColorSchemes.IsValidId(scheme) ? scheme : "brand",
            Shape = ThemeRecipe.Optional(Shape, "square", "rounded", "pill"),
            Size = ThemeRecipe.Optional(Size, "compact", "normal", "roomy"),
            Case = ThemeRecipe.Optional(Case, "normal", "uppercase"),
            Weight = ThemeRecipe.Optional(Weight, "regular", "semibold", "bold"),
        };
    }
}

/// <summary>The button section of a recipe: up to <see cref="ButtonStyleCatalog.MaxCustom"/> custom styles.</summary>
public sealed class RecipeButtons
{
    public List<RecipeButtonStyle>? Styles { get; init; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeButtons Normalize() => new()
    {
        Styles = Styles?.Select(s => s?.Normalize()).OfType<RecipeButtonStyle>()
            .DistinctBy(s => s.Id, StringComparer.Ordinal)
            .Take(ButtonStyleCatalog.MaxCustom)
            .ToList() is { Count: > 0 } list ? list : null,
    };
}

/// <summary>
/// Button styles a theme offers: the built-in ones (compiled for every theme) and the theme's own. A custom style
/// renders as <c>umbfy-btn--primary umbfy-btn--{id}</c>, so a page whose theme lacks it still gets a primary button.
/// </summary>
public static class ButtonStyleCatalog
{
    public const int MaxCustom = 6;

    public static IReadOnlyList<DesignButtonStyle> BuiltIn { get; } =
    [
        new("primary", "Primary", true, "solid", "brand"),
        new("secondary", "Secondary", true, "solid", "soft"),
        new("outline", "Outline", true, "outline", null),
        new("ghost", "Ghost", true, "ghost", null),
        new("text", "Text link", true, "link", null),
        new("destructive", "Destructive", true, "solid", "error"),
    ];

    public static bool IsBuiltIn(string? id) => id is not null && BuiltIn.Any(b => b.Id == id);

    public static IReadOnlyList<DesignButtonStyle> For(ThemeRecipe recipe) =>
    [
        .. BuiltIn,
        .. (recipe.Buttons?.Styles ?? []).Select(s => new DesignButtonStyle(s.Id, s.Name, false, s.Base, s.Scheme)),
    ];

    /// <summary>The CSS of a theme's custom button styles (empty when it has none).</summary>
    public static string Css(RecipeButtons? buttons)
    {
        StringBuilder css = new();
        foreach (RecipeButtonStyle s in buttons?.Styles ?? [])
        {
            string sel = ".umbfy-btn.umbfy-btn--" + s.Id;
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
                    // Outline, ghost and link buttons take the text/link colour of where they sit, so they stay
                    // readable on any background; the scheme only fills them on hover.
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

        return css.ToString();
    }
}
