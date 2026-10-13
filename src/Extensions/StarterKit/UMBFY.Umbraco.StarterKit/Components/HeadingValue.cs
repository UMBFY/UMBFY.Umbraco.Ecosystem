using System.Text.Json;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>Stored value of the Heading editor (SK-08.14): title text plus the HTML element.</summary>
public sealed record HeadingValue(string Text, string Element = "h2")
{
    public static readonly IReadOnlyList<string> Elements = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];

    public int Level =>
        Element.Length == 2 && Element[0] == 'h' && char.IsAsciiDigit(Element[1])
            ? Element[1] - '0'
            : 0;

    /// <summary>
    /// Reads a heading property: JSON from the Heading editor, or a legacy plain string (with optional
    /// legacy <paramref name="levelAlias"/> dropdown).
    /// </summary>
    public static HeadingValue Read(IPublishedElement content, string alias, string? levelAlias = null, string defaultElement = "h2")
    {
        if (PublishedValues.Json<HeadingValueDto>(content, alias) is { } dto)
        {
            return Normalize(dto.Text, dto.Element, defaultElement);
        }

        string? raw = PublishedValues.JsonText(content, alias) ?? PublishedValues.Text(content, alias);
        if (raw is { Length: > 0 } && raw.TrimStart().StartsWith('{'))
        {
            try
            {
                HeadingValueDto? parsed = JsonSerializer.Deserialize<HeadingValueDto>(raw, PropertyEditorJson.Options);
                if (parsed is not null)
                {
                    return Normalize(parsed.Text, parsed.Element, defaultElement);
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

        return new HeadingValue(text, element);
    }

    private static HeadingValue Normalize(string? text, string? element, string defaultElement)
    {
        string tag = (element ?? defaultElement).Trim().ToLowerInvariant();
        if (!Elements.Contains(tag))
        {
            tag = defaultElement;
        }

        return new HeadingValue((text ?? string.Empty).Trim(), tag);
    }

    private sealed record HeadingValueDto(string? Text = null, string? Element = null, string? SchemaVersion = null);
}
