using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Models;

/// <summary>
/// Validated Text Section content (editor-authored).
/// </summary>
public sealed record TextSectionContent(
    string Heading,
    string BodyHtml,
    string? Introduction = null,
    UmbfyButtonGroup? Buttons = null,
    HeadingValue? Title = null)
{
    public bool HasIntroduction => !string.IsNullOrWhiteSpace(Introduction);

    public bool HasButtons => Buttons is { Buttons.Count: > 0 };

    /// <summary>Heading composition value, or a simple title synthesized from <see cref="Heading"/>.</summary>
    public HeadingValue ResolvedTitle => Title ?? new HeadingValue(Heading);
}

/// <summary>
/// Validated Text Section settings (display/behavior).
/// </summary>
public sealed record TextSectionSettings(
    string VariantId,
    ComponentAppearanceSettings Appearance)
{
    public static TextSectionSettings CreateDefault() =>
        new("default", ComponentAppearanceSettings.TextSectionDefaults);
}

/// <summary>
/// Maps raw property bags into validated Text Section models.
/// </summary>
public interface ITextSectionContentMapper
{
    TextSectionContent MapContent(
        string? heading,
        string? body,
        string? introduction,
        IEnumerable<UmbfyButtonInput>? buttons);

    TextSectionSettings MapSettings(
        string? variantId,
        ComponentAppearanceSettings? appearance);
}

public sealed class TextSectionContentMapper : ITextSectionContentMapper
{
    private readonly IButtonGroupResolver _buttons;

    public TextSectionContentMapper(IButtonGroupResolver buttons)
    {
        _buttons = buttons;
    }

    public TextSectionContent MapContent(
        string? heading,
        string? body,
        string? introduction,
        IEnumerable<UmbfyButtonInput>? buttons)
    {
        string safeHeading = (heading ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(safeHeading))
        {
            safeHeading = "Untitled section";
        }

        // Reject script-like headings before Razor encoding.
        if (safeHeading.Contains('<') || safeHeading.Contains('>'))
        {
            safeHeading = HtmlSafety.EncodeText(safeHeading);
        }

        string safeBody = HtmlSafety.SanitizeRichText(body ?? string.Empty);
        string? safeIntro = string.IsNullOrWhiteSpace(introduction)
            ? null
            : introduction.Trim();

        return new TextSectionContent(
            Heading: safeHeading,
            BodyHtml: safeBody,
            Introduction: safeIntro,
            Buttons: _buttons.Resolve(buttons));
    }

    public TextSectionSettings MapSettings(
        string? variantId,
        ComponentAppearanceSettings? appearance) =>
        new(
            string.IsNullOrWhiteSpace(variantId) ? "default" : variantId.Trim(),
            appearance ?? ComponentAppearanceSettings.TextSectionDefaults);
}

/// <summary>
/// Minimal HTML safety helpers for component rendering.
/// </summary>
public static class HtmlSafety
{
    public static string EncodeText(string value) =>
        System.Net.WebUtility.HtmlEncode(value ?? string.Empty);

    /// <summary>
    /// Allows a tightly constrained subset of rich-text tags; strips scripts and event handlers.
    /// </summary>
    public static string SanitizeRichText(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        string trimmed = html.Trim();
        if (trimmed.Contains("<script", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("javascript:", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("onerror=", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("onload=", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("onclick=", StringComparison.OrdinalIgnoreCase))
        {
            return EncodeText(System.Text.RegularExpressions.Regex.Replace(trimmed, "<.*?>", string.Empty));
        }

        // Prefer encoding when content looks like plain text.
        if (!trimmed.Contains('<'))
        {
            return EncodeText(trimmed);
        }

        // Allowlist basic tags by stripping angle brackets outside known safe tags is complex;
        // for SK-05 we encode any content that isn't a simple paragraph wrap.
        if (trimmed.StartsWith("<p>", StringComparison.OrdinalIgnoreCase) &&
            trimmed.EndsWith("</p>", StringComparison.OrdinalIgnoreCase) &&
            trimmed.IndexOf('<', 1) == trimmed.LastIndexOf('<'))
        {
            string inner = trimmed[3..^4];
            return "<p>" + EncodeText(inner) + "</p>";
        }

        return EncodeText(System.Text.RegularExpressions.Regex.Replace(trimmed, "<.*?>", " "));
    }
}
