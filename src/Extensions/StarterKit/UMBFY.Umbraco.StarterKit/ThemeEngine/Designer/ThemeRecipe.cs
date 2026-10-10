using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// What an editor chooses in the Theme Designer: a handful of design decisions (brand colours, fonts,
/// corner style, density…). <see cref="ThemeRecipeBuilder"/> turns it into a complete, validated token
/// set, so editors never deal with individual tokens and every choice stays consistent and readable.
/// Stored as JSON in the Theme node's <c>design</c> property.
/// </summary>
public sealed class ThemeRecipe
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    /// <summary>The built-in theme this one started from (informational; shown in the designer).</summary>
    public string? BasedOn { get; init; }

    public RecipeColors Colors { get; init; } = new();

    public RecipeFonts Fonts { get; init; } = new();

    public RecipeType Type { get; init; } = new();

    public RecipeShape Shape { get; init; } = new();

    public RecipeLayout Layout { get; init; } = new();

    /// <summary><c>off</c> (always light) or <c>auto</c> (follow the visitor's device).</summary>
    public string DarkMode { get; init; } = "off";

    /// <summary>Advanced: individual token values (token id → value), validated like any theme token.</summary>
    public Dictionary<string, string>? Overrides { get; init; }

    /// <summary>Panels only administrators may change: <c>colors</c>, <c>fonts</c>, <c>type</c>, <c>shape</c>, <c>layout</c>, <c>advanced</c>.</summary>
    public List<string>? Locks { get; init; }

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static IReadOnlyList<string> LockablePanels { get; } = ["colors", "fonts", "type", "shape", "layout", "advanced"];

    /// <summary>Parses stored JSON; returns null for empty or unreadable values (the site then uses its fallback theme).</summary>
    public static ThemeRecipe? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ThemeRecipe>(json, Json)?.Normalize();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    /// <summary>Clamps every value to the supported range and drops anything unknown or unsafe.</summary>
    public ThemeRecipe Normalize() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        BasedOn = string.IsNullOrWhiteSpace(BasedOn) ? null : BasedOn.Trim(),
        Colors = (Colors ?? new RecipeColors()).Normalize(),
        Fonts = (Fonts ?? new RecipeFonts()).Normalize(),
        Type = (Type ?? new RecipeType()).Normalize(),
        Shape = (Shape ?? new RecipeShape()).Normalize(),
        Layout = (Layout ?? new RecipeLayout()).Normalize(),
        DarkMode = DarkMode == "auto" ? "auto" : "off",
        Overrides = Overrides?
            .Where(o => DesignTokenIds.All.Contains(o.Key, StringComparer.Ordinal) && !string.IsNullOrWhiteSpace(o.Value)
                        && !CssValueValidation.ContainsUnsafeCss(o.Value))
            .Take(100)
            .ToDictionary(o => o.Key, o => o.Value.Trim(), StringComparer.Ordinal) is { Count: > 0 } overrides
            ? overrides
            : null,
        Locks = Locks?.Where(l => LockablePanels.Contains(l, StringComparer.Ordinal)).Distinct(StringComparer.Ordinal).ToList() is { Count: > 0 } locks
            ? locks
            : null,
    };

    internal static string OneOf(string? value, string fallback, params string[] allowed) =>
        value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : fallback;
}

public sealed class RecipeColors
{
    /// <summary>Main brand colour: buttons, links, highlights.</summary>
    public string Primary { get; init; } = "#2563EB";

    /// <summary>Second brand colour (optional; derived from the primary when empty).</summary>
    public string? Secondary { get; init; }

    /// <summary>Accent for small highlights (optional; defaults to the secondary colour).</summary>
    public string? Accent { get; init; }

    /// <summary><c>white</c>, <c>warm</c>, <c>cool</c>, <c>tinted</c> or a hex colour.</summary>
    public string Background { get; init; } = "white";

    /// <summary>Body text colour (optional; a near-black tinted with the brand colour).</summary>
    public string? Text { get; init; }

    /// <summary>Background of dark sections and the footer (optional; a deep shade of the primary).</summary>
    public string? Dark { get; init; }

    public RecipeColors Normalize() => new()
    {
        Primary = ColorMath.Normalize(Primary) ?? "#2563EB",
        Secondary = ColorMath.Normalize(Secondary),
        Accent = ColorMath.Normalize(Accent),
        Background = Background is "white" or "warm" or "cool" or "tinted"
            ? Background
            : ColorMath.Normalize(Background) ?? "white",
        Text = ColorMath.Normalize(Text),
        Dark = ColorMath.Normalize(Dark),
    };
}

public sealed class RecipeFonts
{
    public RecipeFont Heading { get; init; } = new();

    public RecipeFont Body { get; init; } = new();

    /// <summary>Google Fonts: <c>google</c> (load from Google) or <c>self</c> (copied to this site on first use; no third-party requests).</summary>
    public string Hosting { get; init; } = "google";

    public RecipeFonts Normalize() => new()
    {
        Heading = (Heading ?? new RecipeFont()).Normalize(),
        Body = (Body ?? new RecipeFont()).Normalize(),
        Hosting = ThemeRecipe.OneOf(Hosting, "google", "google", "self"),
    };
}

public sealed class RecipeFont
{
    /// <summary>A catalogue id (<c>google:inter</c>, <c>system:serif</c>) or <c>custom</c>.</summary>
    public string Id { get; init; } = ThemeFontCatalog.DefaultId;

    /// <summary>For custom fonts: the family name.</summary>
    public string? Name { get; init; }

    /// <summary>For custom fonts: sans, serif, display or mono (decides the fallback).</summary>
    public string? Category { get; init; }

    /// <summary>For custom fonts: uploaded .woff2/.woff files from the Media library.</summary>
    public List<RecipeFontFile>? Files { get; init; }

    public ThemeFont Resolve() =>
        Id == "custom" ? ThemeFontCatalog.Custom(Name, Category) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!
                       : ThemeFontCatalog.Find(Id) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!;

    public RecipeFont Normalize()
    {
        if (Id == "custom" && ThemeFontCatalog.Custom(Name, Category) is { } custom)
        {
            return new RecipeFont
            {
                Id = "custom",
                Name = custom.Name,
                Category = custom.Category,
                Files = Files?.Select(f => f.Normalize()).OfType<RecipeFontFile>().Take(8).ToList(),
            };
        }

        return new RecipeFont { Id = ThemeFontCatalog.Find(Id)?.Id ?? ThemeFontCatalog.DefaultId };
    }
}

public sealed class RecipeFontFile
{
    /// <summary>Site-relative media URL of a .woff2 or .woff file.</summary>
    public string Url { get; init; } = string.Empty;

    public int Weight { get; init; } = 400;

    public string Style { get; init; } = "normal";

    public RecipeFontFile? Normalize()
    {
        string url = Url?.Trim() ?? string.Empty;
        bool safe = url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) &&
                    (url.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase) || url.EndsWith(".woff", StringComparison.OrdinalIgnoreCase)) &&
                    url.All(c => char.IsLetterOrDigit(c) || c is '/' or '-' or '_' or '.');
        return safe
            ? new RecipeFontFile { Url = url, Weight = Math.Clamp(Weight / 100 * 100, 100, 900), Style = Style == "italic" ? "italic" : "normal" }
            : null;
    }
}

public sealed class RecipeType
{
    /// <summary>Body text size in pixels (15–20).</summary>
    public int BaseSize { get; init; } = 16;

    /// <summary>Heading size contrast: <c>compact</c>, <c>balanced</c> or <c>dramatic</c>.</summary>
    public string Scale { get; init; } = "balanced";

    public int HeadingWeight { get; init; } = 700;

    public bool UppercaseHeadings { get; init; }

    /// <summary>Line spacing of body text: <c>tight</c>, <c>normal</c> or <c>relaxed</c>.</summary>
    public string LineHeight { get; init; } = "normal";

    public RecipeType Normalize() => new()
    {
        BaseSize = Math.Clamp(BaseSize, 15, 20),
        Scale = ThemeRecipe.OneOf(Scale, "balanced", "compact", "balanced", "dramatic"),
        HeadingWeight = Math.Clamp(HeadingWeight / 100 * 100, 400, 900),
        UppercaseHeadings = UppercaseHeadings,
        LineHeight = ThemeRecipe.OneOf(LineHeight, "normal", "tight", "normal", "relaxed"),
    };
}

public sealed class RecipeShape
{
    /// <summary>Cards, images and panels: <c>sharp</c>, <c>soft</c>, <c>rounded</c> or <c>extra</c>.</summary>
    public string Corners { get; init; } = "soft";

    /// <summary>Buttons: <c>square</c>, <c>rounded</c> or <c>pill</c>.</summary>
    public string Buttons { get; init; } = "rounded";

    /// <summary>Button labels: <c>normal</c> or <c>uppercase</c>.</summary>
    public string ButtonCase { get; init; } = "normal";

    /// <summary>Depth: <c>none</c>, <c>subtle</c> or <c>strong</c>.</summary>
    public string Shadows { get; init; } = "subtle";

    public RecipeShape Normalize() => new()
    {
        Corners = ThemeRecipe.OneOf(Corners, "soft", "sharp", "soft", "rounded", "extra"),
        Buttons = ThemeRecipe.OneOf(Buttons, "rounded", "square", "rounded", "pill"),
        ButtonCase = ThemeRecipe.OneOf(ButtonCase, "normal", "normal", "uppercase"),
        Shadows = ThemeRecipe.OneOf(Shadows, "subtle", "none", "subtle", "strong"),
    };
}

public sealed class RecipeLayout
{
    /// <summary>Content width: <c>narrow</c>, <c>standard</c> or <c>wide</c>.</summary>
    public string Width { get; init; } = "standard";

    /// <summary>Whitespace: <c>compact</c>, <c>balanced</c> or <c>airy</c>.</summary>
    public string Density { get; init; } = "balanced";

    public RecipeLayout Normalize() => new()
    {
        Width = ThemeRecipe.OneOf(Width, "standard", "narrow", "standard", "wide"),
        Density = ThemeRecipe.OneOf(Density, "balanced", "compact", "balanced", "airy"),
    };
}
