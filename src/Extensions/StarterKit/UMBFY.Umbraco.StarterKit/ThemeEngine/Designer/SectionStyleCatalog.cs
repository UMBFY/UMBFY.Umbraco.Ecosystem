using System.Globalization;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A section style as the pickers list it.</summary>
public sealed record DesignSectionStyle(
    string Id,
    string Name,
    bool BuiltIn,
    string? Scheme,
    bool IsDefault = false,
    string? Padding = null,
    string? Radius = null,
    string? Shadow = null,
    string? Border = null,
    string? Align = null,
    string? GradientFrom = null,
    string? GradientTo = null,
    int? GradientAngle = null);

/// <summary>
/// A Section Style defined in a theme (THEME-R05). It is the band a component sits in: background, padding,
/// frame and text alignment. Every field is optional and <c>null</c> means "inherit the Base Content Section",
/// which is the default style (<see cref="StyleRegistry.SectionDefaultId"/>); a named style only states what it
/// changes. Resolution follows ADR-0022: a style sits at level 3, above the theme (level 2) and below a block's
/// own settings (level 5); <see cref="SectionStyleCatalog.AppendSectionBlock"/> says how each property gets there.
/// </summary>
public sealed record RecipeSectionStyle
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Colour scheme painted behind the section (null: the page background).</summary>
    public string? Scheme { get; init; }

    /// <summary>Gradient start scheme (with <see cref="GradientTo"/>); overrides <see cref="Scheme"/>'s fill when both are set.</summary>
    public string? GradientFrom { get; init; }

    /// <summary>Gradient end scheme.</summary>
    public string? GradientTo { get; init; }

    /// <summary>Linear gradient angle in degrees (default 135).</summary>
    public int? GradientAngle { get; init; }

    /// <summary>Vertical padding: <c>none</c>, <c>compact</c>, <c>comfortable</c>, <c>spacious</c> or <c>extra</c>.</summary>
    public string? Padding { get; init; }

    /// <summary>Frame: <c>none</c>, <c>thin</c>, <c>medium</c> or <c>thick</c>.</summary>
    public string? Border { get; init; }

    /// <summary>Corners: <c>square</c>, <c>small</c>, <c>rounded</c> or <c>large</c>.</summary>
    public string? Radius { get; init; }

    /// <summary>Elevation: <c>none</c>, <c>soft</c>, <c>medium</c> or <c>strong</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary>Text alignment inside the section: <c>start</c>, <c>center</c> or <c>end</c>.</summary>
    public string? Align { get; init; }

    public RecipeSectionStyle NormalizeFields()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        string schemeRaw = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string fromRaw = (GradientFrom ?? string.Empty).Trim().ToLowerInvariant();
        string toRaw = (GradientTo ?? string.Empty).Trim().ToLowerInvariant();
        string? from = ColorSchemes.IsValidId(fromRaw) ? fromRaw : null;
        string? to = ColorSchemes.IsValidId(toRaw) ? toRaw : null;
        if (from is null || to is null)
        {
            from = null;
            to = null;
        }

        return this with
        {
            Id = id,
            Name = name.Length == 0
                ? (id == StyleRegistry.SectionDefaultId ? SectionStyleCatalog.DefaultName : id)
                : name[..Math.Min(name.Length, 40)],
            Scheme = ColorSchemes.IsValidId(schemeRaw) ? schemeRaw : null,
            GradientFrom = from,
            GradientTo = to,
            GradientAngle = GradientAngle is >= 0 and <= 360 ? GradientAngle : from is null ? null : 135,
            Padding = ThemeRecipe.Optional(Padding, "none", "compact", "comfortable", "spacious", "extra"),
            Border = ThemeRecipe.Optional(Border, "none", "thin", "medium", "thick"),
            Radius = ThemeRecipe.Optional(Radius, "square", "small", "rounded", "large"),
            Shadow = ThemeRecipe.Optional(Shadow, "none", "soft", "medium", "strong"),
            Align = ThemeRecipe.Optional(Align, "start", "center", "end"),
        };
    }
}

/// <summary>Section Style registry: default + sequential customs (<c>umbfy-sN</c>) with monotonic <see cref="NextId"/>.</summary>
public sealed class RecipeSections
{
    public List<RecipeSectionStyle>? Styles { get; init; }

    /// <summary>Next sequential number to allocate for <c>umbfy-sN</c> (never decreases / reuses).</summary>
    public int NextId { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeSections Normalize()
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        List<RecipeSectionStyle> list = [];
        int next = Math.Max(1, NextId);

        foreach (RecipeSectionStyle? raw in Styles ?? [])
        {
            if (raw is null)
            {
                continue;
            }

            RecipeSectionStyle fields = raw.NormalizeFields();
            string candidate = fields.Id;
            // The base, a key-derived id from the theme's native collection, or the sequential form. No legacy
            // slugs: section styles are new in THEME-R05.
            if (!StyleRegistry.IsSectionId(fields.Id))
            {
                continue;
            }

            if (!taken.Add(candidate))
            {
                continue;
            }

            list.Add(fields);
        }

        // The Base Content Section is not written into an empty registry: a theme that has never defined a
        // section style keeps compiling to byte-identical CSS. It is supplied instead by
        // SectionStyleCatalog.Find / For, so it is always resolvable (permanent) without being stored.
        if (list.Count > StyleRegistry.SoftMaxStyles)
        {
            RecipeSectionStyle? def = list.FirstOrDefault(s => s.Id == StyleRegistry.SectionDefaultId);
            List<RecipeSectionStyle> rest = [.. list.Where(s => s.Id != StyleRegistry.SectionDefaultId)];
            list = def is null
                ? [.. rest.Take(StyleRegistry.SoftMaxStyles)]
                : [def, .. rest.Take(StyleRegistry.SoftMaxStyles - 1)];
        }

        foreach (RecipeSectionStyle s in list)
        {
            if (StyleRegistry.ParseSequentialNumber(s.Id, StyleRegistry.SectionPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }
        }

        return new RecipeSections { Styles = list, NextId = next };
    }
}

/// <summary>
/// Section styles a theme offers: the permanent Base Content Section plus the theme's Section Style registry.
/// A section renders as <c>umbfy-block umbfy-section-style--{id}</c>.
/// </summary>
public static class SectionStyleCatalog
{
    public const int MaxCustom = StyleRegistry.SoftMaxStyles;

    public const string DefaultId = StyleRegistry.SectionDefaultId;

    public const string DefaultName = "Base Content Section";

    /// <summary>Class that applies a section style.</summary>
    public static string ClassFor(string styleId) => "umbfy-section-style--" + styleId;

    public static RecipeSectionStyle CreateDefault() => new()
    {
        Id = DefaultId,
        Name = DefaultName,
        Padding = "comfortable",
    };

    public static bool IsDefault(string? id) => id == DefaultId;

    /// <summary>
    /// The styles a theme offers, the permanent Base Content Section first — the stored one when the theme has
    /// customised it, otherwise the built-in default.
    /// </summary>
    public static IReadOnlyList<DesignSectionStyle> For(ThemeRecipe recipe)
    {
        IReadOnlyList<RecipeSectionStyle> stored = recipe.Sections?.Styles ?? [];
        RecipeSectionStyle @base = stored.FirstOrDefault(s => s.Id == DefaultId) ?? CreateDefault();

        return
        [
            Describe(@base),
            .. stored.Where(s => s.Id != DefaultId).Select(Describe),
        ];
    }

    private static DesignSectionStyle Describe(RecipeSectionStyle s) =>
        new(
            s.Id,
            s.Name,
            BuiltIn: s.Id == DefaultId,
            s.Scheme,
            IsDefault: s.Id == DefaultId,
            s.Padding,
            s.Radius,
            s.Shadow,
            s.Border,
            s.Align,
            s.GradientFrom,
            s.GradientTo,
            s.GradientAngle);

    /// <summary>A theme's section style by id, or null when the id is unknown (the section then renders unstyled).</summary>
    internal static RecipeSectionStyle? Find(string? id, RecipeSections? sections)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        // Resolved, not stored: a style's inherited values have to be the ones the renderer sees too, or the
        // scheme classes it picks would disagree with the stylesheet (V1 issue #433).
        if (Resolved(sections).FirstOrDefault(s => s.Id == id) is { } style)
        {
            return style;
        }

        return id == DefaultId ? CreateDefault() : null;
    }

    /// <summary>The CSS of a theme's Section Style registry, every style resolved against the base.</summary>
    public static string Css(RecipeSections? sections)
    {
        StringBuilder css = new();
        foreach (RecipeSectionStyle s in Resolved(sections))
        {
            AppendSectionBlock(css, s);
        }

        return css.ToString();
    }

    /// <summary>
    /// THEME-R05: every style of the registry with its empty fields filled from the permanent Base Content
    /// Section (V1 issue #433). "Leave a field empty to inherit the base" is what the editor is told, so it has
    /// to be what the style renders: before this, an empty field simply emitted nothing and the section fell
    /// through to the theme's own defaults, which are not the base.
    /// <para>
    /// Inheritance is per property and one level deep: the base, then the style. An explicit choice always wins,
    /// including <c>none</c> — "no padding at all" is a decision, not an absence, so a style that chooses None
    /// does not inherit the base's padding (ADR-0022).
    /// </para>
    /// </summary>
    public static IReadOnlyList<RecipeSectionStyle> Resolved(RecipeSections? sections)
    {
        IReadOnlyList<RecipeSectionStyle> styles = sections?.Styles ?? [];
        RecipeSectionStyle? @base = styles.FirstOrDefault(s => s.Id == DefaultId);

        // A theme that never edited the base has nothing to inherit from: the named styles stand as stored, so an
        // upgraded site renders exactly what it rendered before (V1 issue #433).
        if (@base is null)
        {
            return styles;
        }

        return
        [
            @base,
            .. styles.Where(s => s.Id != DefaultId).Select(s => Inherit(@base, s)),
        ];
    }

    /// <summary>Whether a style declares any value at all, as opposed to inheriting everything.</summary>
    internal static bool DeclaresAnything(RecipeSectionStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);

        return style.Scheme is not null
            || style.GradientFrom is not null
            || style.GradientTo is not null
            || style.GradientAngle is not null
            || style.Padding is not null
            || style.Border is not null
            || style.Radius is not null
            || style.Shadow is not null
            || style.Align is not null;
    }

    /// <summary>Whether the theme stores an edited Base Content Section, so picking it styles anything.</summary>
    public static bool DeclaresBase(RecipeSections? sections) =>
        (sections?.Styles ?? []).Any(s => s.Id == DefaultId && DeclaresAnything(s));

    /// <summary>One named style resolved against the base. A gradient is inherited as a pair or not at all.</summary>
    internal static RecipeSectionStyle Inherit(RecipeSectionStyle @base, RecipeSectionStyle style)
    {
        bool ownGradient = style.GradientFrom is not null && style.GradientTo is not null;

        return style with
        {
            Scheme = style.Scheme ?? @base.Scheme,
            GradientFrom = ownGradient ? style.GradientFrom : @base.GradientFrom,
            GradientTo = ownGradient ? style.GradientTo : @base.GradientTo,
            GradientAngle = ownGradient ? style.GradientAngle : @base.GradientAngle,
            Padding = style.Padding ?? @base.Padding,
            Border = style.Border ?? @base.Border,
            Radius = style.Radius ?? @base.Radius,
            Shadow = style.Shadow ?? @base.Shadow,
            Align = style.Align ?? @base.Align,
        };
    }

    /// <summary>
    /// The classes a section carrying this style renders with. A style's colours come from the existing colour
    /// scheme classes rather than a second colour model (SK-08.12), so a style that names a scheme renders
    /// <c>umbfy-scheme umbfy-scheme--{scheme}</c> next to its own class.
    /// </summary>
    public static IReadOnlyList<string> ClassesFor(RecipeSectionStyle style)
    {
        if (style.Scheme is not { } scheme)
        {
            return [ClassFor(style.Id)];
        }

        // A scheme the theme defines itself also carries the marker the component stylesheet reads for
        // "this band is not one of the twelve built-ins" (eyebrow and stat colours, print rules).
        return ColorSchemes.IsBuiltIn(scheme)
            ? [ClassFor(style.Id), "umbfy-scheme", "umbfy-scheme--" + scheme]
            : [ClassFor(style.Id), "umbfy-scheme", "umbfy-scheme--" + scheme, "umbfy-scheme--custom"];
    }

    /// <summary>
    /// One style's rules, split by what each property competes with (ADR-0022, property-specific declaration):
    /// <list type="bullet">
    /// <item>padding, frame and gradient sit on the style class (0,1,0) so they beat the theme root
    /// (<c>[data-umbfy-theme]</c>), while a block's own padding choice still wins because that sets
    /// <c>--umbfy-block-pad</c> and this sets the <c>--umbfy-section-space</c> it falls back to;</item>
    /// <item>text alignment sits behind <c>:where()</c> (0,0,0) so a block's <c>umbfy-text-*</c> class wins;</item>
    /// <item>colours are not emitted here at all: they come from the scheme classes in
    /// <see cref="ClassesFor"/>.</item>
    /// </list>
    /// </summary>
    internal static void AppendSectionBlock(StringBuilder css, RecipeSectionStyle s)
    {
        StringBuilder body = new();

        if (s.GradientFrom is { } from && s.GradientTo is { } to)
        {
            int angle = s.GradientAngle ?? 135;
            body.Append("background-image:linear-gradient(")
                .Append(angle.ToString(CultureInfo.InvariantCulture)).Append("deg,")
                .Append("var(").Append(ColorSchemes.Var(from, "bg")).Append("),")
                .Append("var(").Append(ColorSchemes.Var(to, "bg")).Append("));");
            if (s.Scheme is null)
            {
                body.Append("color:var(").Append(ColorSchemes.Var(from, "fg")).Append(");");
            }
        }

        body.Append(s.Padding switch
        {
            "none" => "--umbfy-section-space:0;",
            "compact" => "--umbfy-section-space:var(--umbfy-space-8, 2rem);",
            "comfortable" => "--umbfy-section-space:var(--umbfy-space-16, 4rem);",
            "spacious" => "--umbfy-section-space:var(--umbfy-space-24, 6rem);",
            "extra" => "--umbfy-section-space:var(--umbfy-space-32, 8rem);",
            _ => string.Empty,
        });

        body.Append(s.Border switch
        {
            "none" => "border:0;",
            "thin" => "border:1px solid var(--umbfy-color-border-default);",
            "medium" => "border:2px solid var(--umbfy-color-border-default);",
            "thick" => "border:4px solid var(--umbfy-color-border-default);",
            _ => string.Empty,
        });

        body.Append(s.Radius switch
        {
            "square" => "border-radius:0;",
            "small" => "border-radius:var(--umbfy-radius-small, .25rem);",
            "rounded" => "border-radius:var(--umbfy-radius-medium, .5rem);",
            "large" => "border-radius:var(--umbfy-radius-large, 1rem);",
            _ => string.Empty,
        });

        body.Append(s.Shadow switch
        {
            "none" => "box-shadow:none;",
            "soft" => "box-shadow:var(--umbfy-shadow-small, 0 1px 3px rgba(15,23,42,.06));",
            "medium" => "box-shadow:var(--umbfy-shadow-medium, 0 10px 25px rgba(15,23,42,.1));",
            "strong" => "box-shadow:var(--umbfy-shadow-large, 0 20px 45px rgba(15,23,42,.18));",
            _ => string.Empty,
        });

        if (body.Length > 0)
        {
            css.Append('.').Append(ClassFor(s.Id)).Append('{').Append(body).Append("}\n");
        }

        if (s.Align is { } align)
        {
            css.Append(":where(.").Append(ClassFor(s.Id)).Append("){text-align:")
                .Append(align == "start" ? "start" : align == "end" ? "end" : "center").Append(";}\n");
        }
    }
}
