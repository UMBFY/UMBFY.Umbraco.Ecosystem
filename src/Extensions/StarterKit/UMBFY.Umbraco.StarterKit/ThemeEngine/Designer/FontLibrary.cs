using System.Globalization;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// V1 issue #434: one font in a theme's Font Library — a family in a single style and weight, taken from the
/// system stack, Google Fonts or the site's own files.
/// <para>
/// A library entry is what typography roles point at, so it carries its own identity: the Block List entry's
/// key becomes <see cref="Id"/> (<see cref="StyleRegistry.FontIdFor"/>), and renaming or reordering the library
/// never changes which font a role renders in.
/// </para>
/// </summary>
public sealed class RecipeLibraryFont
{
    public const string SourceSystem = ThemeFont.SourceSystem;
    public const string SourceGoogle = ThemeFont.SourceGoogle;
    public const string SourceCustom = ThemeFont.SourceCustom;

    /// <summary>Stable id (<c>umbfy-f…</c>), taken from the collection entry's key.</summary>
    public string Id { get; init; } = string.Empty;

    /// <summary>What editors see in a font list. Empty derives it from the family, style and weight.</summary>
    public string Name { get; init; } = string.Empty;

    /// <summary><c>system</c>, <c>google</c> or <c>custom</c>.</summary>
    public string Source { get; init; } = SourceSystem;

    /// <summary>Catalogue id of the family (<c>system:sans</c>, <c>google:inter</c>); ignored when custom.</summary>
    public string Family { get; init; } = ThemeFontCatalog.DefaultId;

    /// <summary><c>normal</c> or <c>italic</c>.</summary>
    public string Style { get; init; } = "normal";

    /// <summary>100–900, in hundreds.</summary>
    public int Weight { get; init; } = 400;

    /// <summary>Custom fonts: the family name, as it is written in <c>@font-face</c>.</summary>
    public string? CustomName { get; init; }

    /// <summary>Custom fonts: the fallback stack — <c>sans-serif</c>, <c>serif</c>, <c>monospace</c> or <c>cursive</c>.</summary>
    public string? CustomStack { get; init; }

    /// <summary>Custom fonts: the .woff2/.woff files, resolved from the Media library when the theme is saved.</summary>
    public List<RecipeFontFile>? Files { get; init; }

    /// <summary>The family this entry renders in, falling back to the catalogue default.</summary>
    public ThemeFont Resolve() =>
        IsCustom
            ? ThemeFontCatalog.Custom(CustomName, CategoryOfStack(CustomStack)) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!
            : ThemeFontCatalog.Find(Family) ?? ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!;

    public bool IsCustom => string.Equals(Source, SourceCustom, StringComparison.OrdinalIgnoreCase);

    /// <summary>The summary an editor reads, e.g. <c>Helvetica, sans-serif, normal, 400</c>.</summary>
    public string Label()
    {
        if (!string.IsNullOrWhiteSpace(Name))
        {
            return Name.Trim();
        }

        ThemeFont font = Resolve();
        string stack = IsCustom ? CategoryStack(CategoryOfStack(CustomStack)) : CategoryStack(font.Category);
        return string.Join(
            ", ",
            font.Name,
            stack,
            Style,
            Weight.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>The CSS <c>font-family</c> value of this entry.</summary>
    public string Stack() => Resolve().Stack;

    /// <summary>Null when the entry names no usable family, so an empty row never reaches the compiled CSS.</summary>
    public RecipeLibraryFont? Normalize()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        if (id.Length is 0 or > 64 || !id.StartsWith(StyleRegistry.FontPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        string source = ThemeRecipe.OneOf(Source, SourceSystem, SourceSystem, SourceGoogle, SourceCustom);
        bool custom = source == SourceCustom;

        string? customName = null;
        string? customStack = null;
        List<RecipeFontFile>? files = null;
        string family = ThemeFontCatalog.DefaultId;

        if (custom)
        {
            if (ThemeFontCatalog.Custom(CustomName, CategoryOfStack(CustomStack)) is not { } resolved)
            {
                // A custom entry with no usable family name cannot be rendered or referenced.
                return null;
            }

            customName = resolved.Name;
            customStack = CategoryStack(CategoryOfStack(CustomStack));
            files = Files?.Select(f => f.Normalize()).OfType<RecipeFontFile>().Take(8).ToList() is { Count: > 0 } kept
                ? kept
                : null;
        }
        else
        {
            ThemeFont? found = ThemeFontCatalog.Find(Family);
            if (found is null || !string.Equals(found.Source, source, StringComparison.OrdinalIgnoreCase))
            {
                // The source and the family disagree (or the family is gone): follow the family, which is what
                // the editor picked, and let the source follow it rather than dropping the entry.
                found ??= ThemeFontCatalog.Find(ThemeFontCatalog.DefaultId)!;
                source = found.Source;
            }

            family = found.Id;
        }

        string name = (Name ?? string.Empty).Trim();

        return new RecipeLibraryFont
        {
            Id = id,
            Name = name.Length > 60 ? name[..60] : name,
            Source = source,
            Family = family,
            Style = Style == "italic" ? "italic" : "normal",
            Weight = Math.Clamp(Weight / 100 * 100, 100, 900),
            CustomName = customName,
            CustomStack = customStack,
            Files = files,
        };
    }

    /// <summary>The catalogue category a stored fallback stack stands for.</summary>
    internal static string CategoryOfStack(string? stack) => (stack ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "serif" => "serif",
        "monospace" or "mono" => "mono",
        "cursive" or "fantasy" or "display" => "display",
        _ => "sans",
    };

    /// <summary>The fallback stack an editor reads for a category.</summary>
    internal static string CategoryStack(string category) => category switch
    {
        "serif" => "serif",
        "mono" => "monospace",
        "display" => "cursive",
        _ => "sans-serif",
    };
}
