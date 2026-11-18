using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// How one piece of text renders (SK-08.12): its HTML element and the classes/style of its look. The element
/// carries the meaning (an <c>h2</c> stays a level-2 heading whatever its size); the classes carry the look
/// (a theme typography role and optional weight, line height, tracking, family, alignment and per-device role).
/// </summary>
public sealed record UmbfyTextStyle(string Tag, string? Classes = null, string? Style = null)
{
    /// <summary>Elements a heading may use.</summary>
    public static readonly IReadOnlyList<string> HeadingElements = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];

    /// <summary>Elements body text may use.</summary>
    public static readonly IReadOnlyList<string> TextElements = ["p", "div"];

    /// <summary>The theme roles a preset may apply (the Typography picker's presets map onto these).</summary>
    public static readonly IReadOnlyList<string> Roles =
    [
        "type.display-xl", "type.display-l", "type.h1", "type.h2", "type.h3", "type.h4", "type.h5", "type.h6",
        "type.body-large", "type.body", "type.body-small", "type.caption", "type.label", "type.button",
    ];

    /// <summary>
    /// Scheme-relative text colours (SK-08.14). Absolute <c>color.text.*</c> tokens are still accepted for
    /// existing content but the editor offers these instead.
    /// </summary>
    public static readonly IReadOnlyList<string> ColorTokens =
    [
        "scheme.fg", "scheme.muted", "scheme.link", "brand",
        // Legacy absolute tokens (still render; no longer offered in the picker).
        "color.text.primary", "color.text.secondary", "color.text.muted", "color.text.inverse", "color.text.heading", "color.text.link",
        "color.primary", "color.secondary", "color.accent",
    ];

    private static readonly string[] Weights = ["regular", "medium", "semibold", "bold"];
    private static readonly string[] LineHeights = ["tight", "normal", "relaxed"];
    private static readonly string[] LetterSpacings = ["tight", "normal", "wide"];
    private static readonly string[] Families = ["heading", "body", "mono"];
    private static readonly string[] Alignments = ["start", "center", "end", "justify"];
    private static readonly string[] Transforms = ["none", "uppercase", "capitalize"];

    /// <summary>
    /// Resolves a stored typography value. Anything unknown is ignored; an element outside
    /// <paramref name="allowedElements"/> keeps <paramref name="defaultTag"/>.
    /// </summary>
    public static UmbfyTextStyle Resolve(TypographyStyleValue? value, string defaultTag, IReadOnlyList<string>? allowedElements = null)
    {
        if (value is null || value.Mode == StyleValueMode.Inherit)
        {
            return new UmbfyTextStyle(defaultTag);
        }

        allowedElements ??= HeadingElements;
        string tag = value.Element?.Trim().ToLowerInvariant() is { } element && allowedElements.Contains(element) ? element : defaultTag;

        List<string> classes = [];
        if (TextStyleCatalog.CustomId(value.RoleId) is { } presetId && ColorSchemes.IsValidId(presetId))
        {
            classes.Add("umbfy-type-preset--" + presetId);
        }
        else if (Role(value.RoleId) is { } role)
        {
            classes.Add("umbfy-type-" + role);
        }

        if (Role(value.Responsive?.Tablet) is { } tablet)
        {
            classes.Add("umbfy-md-type-" + tablet);
        }

        if (Role(value.Responsive?.Mobile) is { } mobile)
        {
            classes.Add("umbfy-sm-type-" + mobile);
        }

        AddChoice(classes, "umbfy-fw-", value.Weight, Weights);
        AddChoice(classes, "umbfy-lh-", value.LineHeight, LineHeights);
        AddChoice(classes, "umbfy-ls-", value.LetterSpacing, LetterSpacings);
        AddChoice(classes, "umbfy-ff-", value.Family, Families);
        AddChoice(classes, "umbfy-text-", value.Alignment, Alignments);
        AddChoice(classes, "umbfy-tt-", value.TextTransform, Transforms);

        string? style = ColorStyle(value.ColorTokenId);

        return new UmbfyTextStyle(tag, classes.Count == 0 ? null : string.Join(' ', classes), style);
    }

    /// <summary>The role part of a class (<c>type.h2</c> → <c>h2</c>), or null when not a theme role.</summary>
    internal static string? Role(string? roleId) =>
        roleId?.Trim() is { } id && Roles.Contains(id) ? id["type.".Length..] : null;

    private static string? ColorStyle(string? colorTokenId)
    {
        string? color = colorTokenId?.Trim();
        if (color is null || !ColorTokens.Contains(color))
        {
            return null;
        }

        return color switch
        {
            "scheme.fg" => "color:var(--umbfy-s-fg,var(--umbfy-color-text-primary))",
            "scheme.muted" => "color:var(--umbfy-s-muted,var(--umbfy-color-text-muted))",
            "scheme.link" => "color:var(--umbfy-s-link,var(--umbfy-color-text-link))",
            "brand" => "color:var(--umbfy-color-primary)",
            _ => "color:var(--umbfy-" + color.Replace('.', '-') + ")",
        };
    }

    private static void AddChoice(List<string> classes, string prefix, string? value, string[] allowed)
    {
        string? v = value?.Trim().ToLowerInvariant();
        if (v is not null && allowed.Contains(v))
        {
            classes.Add(prefix + v);
        }
    }

    /// <summary>The opening tag, with <paramref name="baseClass"/> first, e.g. <c>&lt;h2 class="umbfy-section-heading umbfy-type-display-l"&gt;</c>.</summary>
    public string Open(string? baseClass = null, string? id = null)
    {
        StringBuilder sb = new();
        sb.Append('<').Append(Tag);
        string classes = string.Join(' ', new[] { baseClass, Classes }.Where(c => !string.IsNullOrWhiteSpace(c)));
        if (classes.Length > 0)
        {
            sb.Append(" class=\"").Append(WebUtility.HtmlEncode(classes)).Append('"');
        }

        if (!string.IsNullOrEmpty(id))
        {
            sb.Append(" id=\"").Append(WebUtility.HtmlEncode(id)).Append('"');
        }

        if (Style is not null)
        {
            sb.Append(" style=\"").Append(WebUtility.HtmlEncode(Style)).Append('"');
        }

        return sb.Append('>').ToString();
    }

    public string Close() => "</" + Tag + ">";

    /// <summary>The heading level of <see cref="Tag"/> (1–6), or 0 for paragraph-like elements.</summary>
    public int Level => Tag.Length == 2 && Tag[0] == 'h' && char.IsAsciiDigit(Tag[1]) ? Tag[1] - '0' : 0;
}
