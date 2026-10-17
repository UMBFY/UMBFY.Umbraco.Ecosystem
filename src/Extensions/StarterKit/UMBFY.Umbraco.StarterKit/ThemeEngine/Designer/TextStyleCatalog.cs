using System.Globalization;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// A Content Style defined in a theme. Editors pick it on typography / Content Style settings.
/// Optional scheme or gradient gives the text a background.
/// </summary>
public sealed record RecipeTextStyle
{
    public string Id { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>Theme type role this style is based on (<c>type.h2</c>, <c>type.body</c>, …).</summary>
    public string RoleId { get; init; } = "type.h2";

    /// <summary><c>Display</c>, <c>Heading</c>, <c>Body</c> or <c>Small</c>.</summary>
    public string Group { get; init; } = "Heading";

    /// <summary><c>regular</c>, <c>medium</c>, <c>semibold</c> or <c>bold</c> (null follows the role).</summary>
    public string? Weight { get; init; }

    /// <summary>Colour scheme used as a background behind the text (null: no background).</summary>
    public string? Scheme { get; init; }

    /// <summary>Gradient start scheme (with <see cref="GradientTo"/>); overrides <see cref="Scheme"/> when both are set.</summary>
    public string? GradientFrom { get; init; }

    /// <summary>Gradient end scheme.</summary>
    public string? GradientTo { get; init; }

    /// <summary>Linear gradient angle in degrees (default 135).</summary>
    public int? GradientAngle { get; init; }

    public RecipeTextStyle? NormalizeFields()
    {
        string role = (RoleId ?? string.Empty).Trim().ToLowerInvariant();
        if (!role.StartsWith("type.", StringComparison.Ordinal) ||
            TextStyleCatalog.RoleSuffix(role) is null)
        {
            role = Group is "Body" or "Small" ? "type.body" : "type.h2";
        }

        string name = (Name ?? string.Empty).Trim();
        string group = ThemeRecipe.OneOf(Group, "Heading", "Display", "Heading", "Body", "Small");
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

        string id = (Id ?? string.Empty).Trim().ToLowerInvariant();
        return this with
        {
            Id = id,
            Name = name.Length == 0
                ? (id == StyleRegistry.ContentDefaultId ? "Default Content" : id)
                : name[..Math.Min(name.Length, 40)],
            RoleId = role,
            Group = group,
            Weight = ThemeRecipe.Optional(Weight, "regular", "medium", "semibold", "bold"),
            Scheme = from is null ? scheme : null,
            GradientFrom = from,
            GradientTo = to,
            GradientAngle = GradientAngle is >= 0 and <= 360 ? GradientAngle : from is null ? null : 135,
        };
    }
}

/// <summary>Content Style registry: default + sequential customs (<c>umbfy-cN</c>) with monotonic <see cref="NextId"/>.</summary>
public sealed class RecipeTextStyles
{
    public List<RecipeTextStyle>? Styles { get; init; }

    /// <summary>Next sequential number to allocate for <c>umbfy-cN</c> (never decreases / reuses).</summary>
    public int NextId { get; init; } = 1;

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsEmpty => Styles is not { Count: > 0 };

    public RecipeTextStyles Normalize()
    {
        HashSet<string> taken = new(StringComparer.Ordinal);
        List<RecipeTextStyle> list = [];
        int next = Math.Max(1, NextId);

        foreach (RecipeTextStyle? raw in Styles ?? [])
        {
            if (raw?.NormalizeFields() is not { } fields)
            {
                continue;
            }

            string candidate = fields.Id;
            bool isDefault = candidate == StyleRegistry.ContentDefaultId;
            bool isSequential = StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.ContentPrefix) is not null;
            bool isLegacySlug = ColorSchemes.IsValidId(candidate)
                && !isDefault
                && !TextStyleCatalog.BuiltInIds.Contains(candidate);

            // Keep legacy slug IDs (content compat); new styles from the designer use umbfy-cN.
            if (!isDefault && !isSequential && !isLegacySlug)
            {
                continue;
            }

            if (taken.Contains(candidate) || list.Any(s => s.Id == candidate))
            {
                continue;
            }

            taken.Add(candidate);
            if (StyleRegistry.ParseSequentialNumber(candidate, StyleRegistry.ContentPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }

            list.Add(fields with
            {
                Name = string.IsNullOrWhiteSpace(fields.Name) || fields.Name == candidate
                    ? (candidate == StyleRegistry.ContentDefaultId ? "Default Content" : fields.Name)
                    : fields.Name,
            });
        }

        if (list.All(s => s.Id != StyleRegistry.ContentDefaultId))
        {
            list.Insert(0, TextStyleCatalog.CreateDefault());
            taken.Add(StyleRegistry.ContentDefaultId);
        }

        if (list.Count > StyleRegistry.SoftMaxStyles)
        {
            RecipeTextStyle def = list.First(s => s.Id == StyleRegistry.ContentDefaultId);
            list = [def, .. list.Where(s => s.Id != StyleRegistry.ContentDefaultId).Take(StyleRegistry.SoftMaxStyles - 1)];
        }

        foreach (RecipeTextStyle s in list)
        {
            if (StyleRegistry.ParseSequentialNumber(s.Id, StyleRegistry.ContentPrefix) is { } n)
            {
                next = Math.Max(next, n + 1);
            }
        }

        return new RecipeTextStyles { Styles = list, NextId = next };
    }
}

/// <summary>
/// Content Styles a theme offers: built-in type roles (every theme) plus the theme's Content Style registry.
/// A custom style renders as <c>umbfy-type-preset--{id}</c> and <c>umbfy-content--{id}</c>,
/// and stores as role id <c>text-style.{id}</c>.
/// </summary>
public static class TextStyleCatalog
{
    public const int MaxCustom = StyleRegistry.SoftMaxStyles;

    public const string RolePrefix = "text-style.";

    public const string DefaultId = StyleRegistry.ContentDefaultId;

    /// <summary>Ids reserved so a custom style never shadows a built-in type-role preset id.</summary>
    public static IReadOnlySet<string> BuiltInIds { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "display-xl", "display-l", "display-m", "heading-xl", "heading-l", "heading-m", "heading-s",
        "body-l", "body-m", "body-s", "caption", "eyebrow",
    };

    public static RecipeTextStyle CreateDefault() => new()
    {
        Id = DefaultId,
        Name = "Default Content",
        RoleId = "type.body",
        Group = "Body",
    };

    public static bool IsCustomRole(string? roleId) =>
        roleId is not null && roleId.StartsWith(RolePrefix, StringComparison.Ordinal);

    public static string? CustomId(string? roleId) =>
        IsCustomRole(roleId) ? roleId![RolePrefix.Length..] : null;

    public static string RoleIdFor(string styleId) => RolePrefix + styleId;

    public static string? RoleSuffix(string? roleId)
    {
        if (roleId?.Trim() is not { } id || !id.StartsWith("type.", StringComparison.Ordinal))
        {
            return null;
        }

        string suffix = id["type.".Length..];
        return suffix is "display-xl" or "display-l" or "h1" or "h2" or "h3" or "h4" or "h5" or "h6"
            or "body-large" or "body" or "body-small" or "caption" or "label" or "button"
            ? suffix
            : null;
    }

    /// <summary>CSS for a theme's Content Styles.</summary>
    public static string Css(RecipeTextStyles? text)
    {
        StringBuilder css = new();
        foreach (RecipeTextStyle s in text?.Styles ?? [])
        {
            AppendStyleBlock(css, ".umbfy-type-preset--" + s.Id, s);
            AppendStyleBlock(css, ".umbfy-content--" + s.Id, s);
        }

        return css.ToString();
    }

    private static void AppendStyleBlock(StringBuilder css, string sel, RecipeTextStyle s)
    {
        string? role = RoleSuffix(s.RoleId);
        css.Append(sel).Append('{');
        if (role is not null)
        {
            css.Append("font-size:var(--umbfy-type-").Append(role).Append("-size,1rem);")
                .Append("font-weight:var(--umbfy-type-").Append(role).Append("-weight,400);")
                .Append("line-height:var(--umbfy-type-").Append(role).Append("-line-height,1.4);")
                .Append("letter-spacing:var(--umbfy-type-").Append(role).Append("-letter-spacing,normal);");
        }

        css.Append(s.Weight switch
        {
            "regular" => "font-weight:400;",
            "medium" => "font-weight:500;",
            "semibold" => "font-weight:600;",
            "bold" => "font-weight:700;",
            _ => string.Empty,
        });

        if (s.GradientFrom is not null && s.GradientTo is not null)
        {
            int angle = s.GradientAngle ?? 135;
            css.Append("background:linear-gradient(")
                .Append(angle.ToString(CultureInfo.InvariantCulture)).Append("deg,")
                .Append("var(").Append(ColorSchemes.Var(s.GradientFrom, "bg")).Append("),")
                .Append("var(").Append(ColorSchemes.Var(s.GradientTo, "bg")).Append("));")
                .Append("color:var(").Append(ColorSchemes.Var(s.GradientFrom, "fg")).Append(");")
                .Append("padding:.35em .6em;border-radius:var(--umbfy-radius-medium,.5rem);");
        }
        else if (s.Scheme is not null)
        {
            css.Append("background:var(").Append(ColorSchemes.Var(s.Scheme, "bg")).Append(");")
                .Append("color:var(").Append(ColorSchemes.Var(s.Scheme, "fg")).Append(");")
                .Append("padding:.35em .6em;border-radius:var(--umbfy-radius-medium,.5rem);");
        }

        css.Append("}\n");
    }
}
