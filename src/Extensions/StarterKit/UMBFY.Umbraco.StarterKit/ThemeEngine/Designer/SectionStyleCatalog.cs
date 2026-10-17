using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>A Section Style preset: background scheme/gradient plus optional spacing/radius/shadow tokens.</summary>
public sealed record RecipeSectionStyle
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Colour scheme id for a solid section background (null = inherit / transparent).</summary>
    public string? Scheme { get; init; }

    public string? GradientFrom { get; init; }

    public string? GradientTo { get; init; }

    public int? GradientAngle { get; init; }

    /// <summary><c>none</c>, <c>subtle</c>, <c>soft</c>, <c>elevated</c>.</summary>
    public string? Shadow { get; init; }

    /// <summary><c>none</c>, <c>small</c>, <c>medium</c>, <c>large</c>.</summary>
    public string? Radius { get; init; }

    /// <summary><c>compact</c>, <c>normal</c>, <c>spacious</c>.</summary>
    public string? Padding { get; init; }

    public RecipeSectionStyle NormalizeFields()
    {
        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        string name = (Name ?? string.Empty).Trim();
        string? schemeRaw = (Scheme ?? string.Empty).Trim().ToLowerInvariant();
        string? scheme = ColorSchemes.IsValidId(schemeRaw) ? schemeRaw : null;
        string? fromRaw = (GradientFrom ?? string.Empty).Trim().ToLowerInvariant();
        string? toRaw = (GradientTo ?? string.Empty).Trim().ToLowerInvariant();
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
                ? (id == StyleRegistry.SectionDefaultId ? "Default Section" : id)
                : name[..Math.Min(name.Length, 40)],
            Scheme = from is null ? scheme : null,
            GradientFrom = from,
            GradientTo = to,
            GradientAngle = GradientAngle is >= 0 and <= 360 ? GradientAngle : from is null ? null : 180,
            Shadow = ThemeRecipe.Optional(Shadow, "none", "subtle", "soft", "elevated"),
            Radius = ThemeRecipe.Optional(Radius, "none", "small", "medium", "large"),
            Padding = ThemeRecipe.Optional(Padding, "compact", "normal", "spacious"),
        };
    }
}

/// <summary>Section Style registry: default + sequential <c>umbfy-sN</c>.</summary>
public sealed class RecipeSectionStyles
{
    public List<RecipeSectionStyle>? Styles { get; init; }

    public int NextId { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeSectionStyles Normalize()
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
            bool isDefault = candidate == StyleRegistry.SectionDefaultId;
            bool isSequential = StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.SectionPrefix) is not null;
            bool isLegacySlug = ColorSchemes.IsValidId(candidate) && !isDefault;

            if (!isDefault && !isSequential && !isLegacySlug)
            {
                continue;
            }

            if (taken.Contains(candidate))
            {
                continue;
            }

            taken.Add(candidate);
            if (StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.SectionPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }

            list.Add(fields);
        }

        if (list.All(s => s.Id != StyleRegistry.SectionDefaultId))
        {
            list.Insert(0, SectionStyleCatalog.CreateDefault());
        }

        if (list.Count > StyleRegistry.SoftMaxStyles)
        {
            RecipeSectionStyle def = list.First(s => s.Id == StyleRegistry.SectionDefaultId);
            list = [def, .. list.Where(s => s.Id != StyleRegistry.SectionDefaultId).Take(StyleRegistry.SoftMaxStyles - 1)];
        }

        foreach (RecipeSectionStyle s in list)
        {
            if (StyleRegistry.ParseSequentialNumber(s.Id, StyleRegistry.SectionPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }
        }

        return new RecipeSectionStyles { Styles = list, NextId = next };
    }
}

public static class SectionStyleCatalog
{
    public const string DefaultId = StyleRegistry.SectionDefaultId;

    public static RecipeSectionStyle CreateDefault() => new()
    {
        Id = DefaultId,
        Name = "Default Section",
        Padding = "normal",
    };

    public static string Css(RecipeSectionStyles? sections)
    {
        StringBuilder css = new();
        foreach (RecipeSectionStyle s in sections?.Styles ?? [])
        {
            string sel = ".umbfy-section--" + s.Id;
            css.Append(sel).Append('{');
            if (s.GradientFrom is not null && s.GradientTo is not null)
            {
                int angle = s.GradientAngle ?? 180;
                css.Append("background:linear-gradient(").Append(angle)
                    .Append("deg,var(").Append(ColorSchemes.Var(s.GradientFrom, "bg")).Append("),var(")
                    .Append(ColorSchemes.Var(s.GradientTo, "bg")).Append("));")
                    .Append("color:var(").Append(ColorSchemes.Var(s.GradientFrom, "fg")).Append(");");
            }
            else if (s.Scheme is not null)
            {
                css.Append("background:var(").Append(ColorSchemes.Var(s.Scheme, "bg")).Append(");")
                    .Append("color:var(").Append(ColorSchemes.Var(s.Scheme, "fg")).Append(");");
            }

            css.Append(s.Shadow switch
            {
                "subtle" => "box-shadow:0 1px 3px rgba(15,23,42,.1);",
                "soft" => "box-shadow:0 6px 18px rgba(15,23,42,.1);",
                "elevated" => "box-shadow:0 18px 40px rgba(15,23,42,.16);",
                "none" => "box-shadow:none;",
                _ => string.Empty,
            });
            css.Append(s.Radius switch
            {
                "small" => "border-radius:var(--umbfy-radius-small,.375rem);",
                "medium" => "border-radius:var(--umbfy-radius-medium,.5rem);",
                "large" => "border-radius:var(--umbfy-radius-large,1rem);",
                "none" => "border-radius:0;",
                _ => string.Empty,
            });
            css.Append(s.Padding switch
            {
                "compact" => "padding-block:var(--umbfy-space-8,2rem);",
                "spacious" => "padding-block:var(--umbfy-space-20,5rem);",
                "normal" => "padding-block:var(--umbfy-space-12,3rem);",
                _ => string.Empty,
            });
            css.Append("}\n");
        }

        return css.ToString();
    }
}
