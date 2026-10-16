using System.Text.Json;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Stored value of the Heading editor: title, HTML tag, optional eyebrow, typography weight,
/// decorative line placement and width.
/// </summary>
public sealed record HeadingValue(
    string Text,
    string Element = "h2",
    string? Eyebrow = null,
    string EyebrowPosition = "top",
    string EyebrowAlign = "start",
    string Weight = "m",
    string Line = "none",
    string LineWidth = "m")
{
    public static readonly IReadOnlyList<string> Elements = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];
    public static readonly IReadOnlyList<string> Positions = ["top", "bottom", "none"];
    public static readonly IReadOnlyList<string> Aligns = ["start", "center", "end"];
    public static readonly IReadOnlyList<string> Weights = ["s", "m", "l", "d"];
    public static readonly IReadOnlyList<string> Lines = ["none", "top", "bottom", "eyebrow-top", "eyebrow-bottom"];
    public static readonly IReadOnlyList<string> LineWidths = ["s", "m", "l"];

    /// <summary>UFM fragment for Block Grid / Block List labels (avoids [object Object] on Plain.Json).</summary>
    public const string LabelExpression =
        "${heading?.text || (typeof heading === 'string' ? heading : 'Untitled')}";

    public int Level =>
        Element.Length == 2 && Element[0] == 'h' && char.IsAsciiDigit(Element[1])
            ? Element[1] - '0'
            : 0;

    public bool HasEyebrow => !string.IsNullOrWhiteSpace(Eyebrow);

    /// <summary>Eyebrow is shown when text exists and position is not <c>none</c>.</summary>
    public bool ShowsEyebrow => HasEyebrow && !string.Equals(EyebrowPosition, "none", StringComparison.Ordinal);

    /// <summary>
    /// Line placement after resolving eyebrow-disabled cases (eyebrow lines become <c>none</c>).
    /// </summary>
    public string EffectiveLine
    {
        get
        {
            if (!ShowsEyebrow && Line is "eyebrow-top" or "eyebrow-bottom")
            {
                return "none";
            }

            return Lines.Contains(Line) ? Line : "none";
        }
    }

    public string WeightClass => Weight switch
    {
        "s" => "umbfy-heading--weight-s",
        "l" => "umbfy-heading--weight-l",
        "d" => "umbfy-heading--weight-d",
        _ => "umbfy-heading--weight-m",
    };

    public string LineClass => EffectiveLine switch
    {
        "top" => "umbfy-heading--line-top",
        "bottom" => "umbfy-heading--line-bottom",
        "eyebrow-top" => "umbfy-heading--line-eyebrow-top",
        "eyebrow-bottom" => "umbfy-heading--line-eyebrow-bottom",
        _ => string.Empty,
    };

    public string LineWidthClass =>
        EffectiveLine is "none" or ""
            ? string.Empty
            : LineWidth switch
            {
                "s" => "umbfy-heading--line-width-s",
                "l" => "umbfy-heading--line-width-l",
                _ => "umbfy-heading--line-width-m",
            };

    public string EyebrowAlignClass => EyebrowAlign switch
    {
        "center" => "umbfy-heading__eyebrow--center",
        "end" => "umbfy-heading__eyebrow--end",
        _ => "umbfy-heading__eyebrow--start",
    };

    public string AlignClass => EyebrowAlign switch
    {
        "center" => "umbfy-heading--align-center",
        "end" => "umbfy-heading--align-end",
        _ => "umbfy-heading--align-start",
    };

    /// <summary>
    /// Reads a heading property: JSON from the Heading editor, or a legacy plain string (with optional
    /// legacy <paramref name="levelAlias"/> dropdown). When <paramref name="legacyEyebrowAlias"/> is set,
    /// a separate eyebrow TextBox fills in if the JSON has none.
    /// </summary>
    public static HeadingValue Read(
        IPublishedElement content,
        string alias,
        string? levelAlias = null,
        string defaultElement = "h2",
        string? legacyEyebrowAlias = null)
    {
        HeadingValue value;
        if (PublishedValues.Json<HeadingValueDto>(content, alias) is { } dto)
        {
            value = Normalize(dto, defaultElement);
        }
        else
        {
            string? raw = PublishedValues.JsonText(content, alias) ?? PublishedValues.Text(content, alias);
            if (raw is { Length: > 0 } && raw.TrimStart().StartsWith('{'))
            {
                try
                {
                    HeadingValueDto? parsed = JsonSerializer.Deserialize<HeadingValueDto>(raw, PropertyEditorJson.Options);
                    if (parsed is not null)
                    {
                        value = Normalize(parsed, defaultElement);
                        return WithLegacyEyebrow(value, content, legacyEyebrowAlias);
                    }
                }
                catch (JsonException)
                {
                    // Fall through to plain text.
                }
            }

            string text = (raw ?? string.Empty).Trim();
            string element = defaultElement;
            if (levelAlias is not null && PublishedValues.Text(content, levelAlias) is { Length: > 0 } level)
            {
                string tag = level.Trim().ToLowerInvariant();
                if (tag.Length == 1 && char.IsAsciiDigit(tag[0]))
                {
                    tag = "h" + tag;
                }

                if (Elements.Contains(tag))
                {
                    element = tag;
                }
            }

            value = new HeadingValue(text, element);
        }

        return WithLegacyEyebrow(value, content, legacyEyebrowAlias);
    }

    private static HeadingValue WithLegacyEyebrow(HeadingValue value, IPublishedElement content, string? legacyEyebrowAlias)
    {
        if (value.HasEyebrow || string.IsNullOrWhiteSpace(legacyEyebrowAlias))
        {
            return value;
        }

        string? legacy = PublishedValues.Text(content, legacyEyebrowAlias);
        return string.IsNullOrWhiteSpace(legacy)
            ? value
            : value with { Eyebrow = legacy.Trim() };
    }

    /// <summary>
    /// Parses a Heading editor value from JSON (draft Visual Editor payloads) or a plain string.
    /// Does not touch content storage.
    /// </summary>
    public static HeadingValue Parse(JsonElement raw, string defaultElement = "h2")
    {
        if (raw.ValueKind == JsonValueKind.String)
        {
            return new HeadingValue(raw.GetString()?.Trim() ?? string.Empty, defaultElement);
        }

        if (raw.ValueKind != JsonValueKind.Object)
        {
            return new HeadingValue(string.Empty, defaultElement);
        }

        HeadingValueDto? dto = JsonSerializer.Deserialize<HeadingValueDto>(raw.GetRawText(), PropertyEditorJson.Options);
        return dto is null ? new HeadingValue(string.Empty, defaultElement) : Normalize(dto, defaultElement);
    }

    /// <summary>Parses an untyped bag (string or object) from a draft property editor value.</summary>
    public static HeadingValue Parse(object? raw, string defaultElement = "h2")
    {
        if (raw is null)
        {
            return new HeadingValue(string.Empty, defaultElement);
        }

        if (raw is string s)
        {
            string trimmed = s.Trim();
            if (trimmed.StartsWith('{'))
            {
                try
                {
                    HeadingValueDto? dto = JsonSerializer.Deserialize<HeadingValueDto>(trimmed, PropertyEditorJson.Options);
                    if (dto is not null)
                    {
                        return Normalize(dto, defaultElement);
                    }
                }
                catch (JsonException)
                {
                    // plain text
                }
            }

            return new HeadingValue(trimmed, defaultElement);
        }

        if (raw is JsonElement el)
        {
            return Parse(el, defaultElement);
        }

        try
        {
            string json = JsonSerializer.Serialize(raw, PropertyEditorJson.Options);
            HeadingValueDto? dto = JsonSerializer.Deserialize<HeadingValueDto>(json, PropertyEditorJson.Options);
            return dto is null ? new HeadingValue(string.Empty, defaultElement) : Normalize(dto, defaultElement);
        }
        catch (JsonException)
        {
            return new HeadingValue(raw.ToString()?.Trim() ?? string.Empty, defaultElement);
        }
    }

    private static HeadingValue Normalize(HeadingValueDto dto, string defaultElement)
    {
        string tag = (dto.Element ?? defaultElement).Trim().ToLowerInvariant();
        if (!Elements.Contains(tag))
        {
            tag = defaultElement;
        }

        string position = Pick(dto.EyebrowPosition, Positions, "top");
        string align = Pick(dto.EyebrowAlign, Aligns, "start");
        string weight = Pick(dto.Weight, Weights, "m");
        string line = Pick(dto.Line, Lines, "none");
        string lineWidth = Pick(dto.LineWidth, LineWidths, "m");
        string? eyebrow = string.IsNullOrWhiteSpace(dto.Eyebrow) ? null : dto.Eyebrow.Trim();

        return new HeadingValue(
            (dto.Text ?? string.Empty).Trim(),
            tag,
            eyebrow,
            position,
            align,
            weight,
            line,
            lineWidth);
    }

    private static string Pick(string? raw, IReadOnlyList<string> allowed, string fallback)
    {
        string v = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return allowed.Contains(v) ? v : fallback;
    }

    private sealed record HeadingValueDto(
        string? Text = null,
        string? Element = null,
        string? Eyebrow = null,
        string? EyebrowPosition = null,
        string? EyebrowAlign = null,
        string? Weight = null,
        string? Line = null,
        string? LineWidth = null,
        string? SchemaVersion = null);
}
