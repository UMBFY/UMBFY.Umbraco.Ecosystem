using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Buttons;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Stored value of the Outro composition (<c>umbfyBlockOutro</c>): the optional closing block under a section.
/// 0.104 (#435).
/// </summary>
/// <param name="Show">The outro's own switch. An element without the composition reads <c>false</c>.</param>
/// <param name="Heading">Title, HTML tag, eyebrow, weight and line — the same editor the intro uses.</param>
/// <param name="DescriptionHtml">Rich text, already safe markup.</param>
/// <param name="Buttons">Closing call-to-action buttons.</param>
public sealed record OutroValue(
    bool Show,
    HeadingValue Heading,
    string? DescriptionHtml = null,
    UmbfyButtonGroup? Buttons = null)
{
    /// <summary>True when the outro is on and holds something worth a wrapper.</summary>
    public bool HasContent =>
        Show
        && (Heading.ShowsEyebrow
            || !string.IsNullOrWhiteSpace(Heading.Text)
            || !string.IsNullOrWhiteSpace(DescriptionHtml)
            || Buttons is { Buttons.Count: > 0 });

    /// <summary>True when the heading or the rich text would render; buttons are appended by the renderer.</summary>
    public bool HasText =>
        Heading.ShowsEyebrow || !string.IsNullOrWhiteSpace(Heading.Text) || !string.IsNullOrWhiteSpace(DescriptionHtml);
}

/// <summary>
/// Shared HTML for the closing block. Reuses <see cref="HeadingMarkup"/> for the heading chrome and the lead, so
/// eyebrow placement, weight, line and tag behave exactly as they do in the intro — there is no second heading
/// renderer. Buttons are appended by the caller, which owns link resolution.
/// </summary>
public static class OutroMarkup
{
    /// <summary>Wrapper element, closed with <see cref="CloseTag"/>.</summary>
    public const string CloseTag = "</footer>";

    /// <summary>
    /// Opens the outro and writes its heading and rich text. Returns false when there is nothing to show, in which
    /// case nothing was written and <see cref="CloseTag"/> must not be appended.
    /// </summary>
    public static bool TryOpen(StringBuilder sb, OutroValue? outro, UmbfyTextStyle? headingStyle, UmbfyTextStyle? leadStyle, string? sectionAlign)
    {
        if (outro is not { HasContent: true })
        {
            return false;
        }

        sb.Append("<footer class=\"umbfy-section-outro\">");
        if (outro.HasText)
        {
            HeadingValue chrome = HeadingMarkup.FollowSection(outro.Heading, sectionAlign);
            sb.Append(HeadingMarkup.RenderIntro(
                chrome,
                new HeadingMarkup.Options(
                    HeadingClass: "umbfy-section-outro__heading",
                    HeaderClass: null,
                    HeadingStyle: headingStyle,
                    LeadStyle: leadStyle,
                    LeadHtml: outro.DescriptionHtml,
                    LeadIsEncoded: true)));
        }

        return true;
    }
}
