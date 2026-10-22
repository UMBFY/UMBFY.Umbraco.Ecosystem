using System.Net;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Shared HTML for the Heading composition (<c>umbfyBlockHeading</c>): title, eyebrow, weight and line.
/// Used by Hero, Text Section and marketing section headers so one change applies everywhere.
/// </summary>
public static class HeadingMarkup
{
    // HeaderClass wraps eyebrow + title + lead; LeadHtml is encoded (or already-safe) lead copy.
    public sealed record Options(
        string BlockClass = "umbfy-heading",
        string HeadingClass = "umbfy-section-heading",
        string EyebrowClass = "umbfy-eyebrow",
        string? LeadClass = "umbfy-lead",
        UmbfyTextStyle? HeadingStyle = null,
        UmbfyTextStyle? LeadStyle = null,
        string? HeaderClass = "umbfy-section-header",
        string? LeadHtml = null,
        bool LeadIsEncoded = true);

    /// <summary>Section intro (header + heading chrome + optional lead). Empty when nothing to show.</summary>
    public static string RenderIntro(HeadingValue heading, Options? options = null)
    {
        Options o = options ?? new Options();
        bool hasLead = !string.IsNullOrWhiteSpace(o.LeadHtml);
        bool hasTitle = !string.IsNullOrWhiteSpace(heading.Text);
        if (!heading.ShowsEyebrow && !hasTitle && !hasLead)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        if (!string.IsNullOrWhiteSpace(o.HeaderClass))
        {
            sb.Append("<header class=\"").Append(E(o.HeaderClass)).Append("\">");
        }

        AppendChrome(sb, heading, o);

        if (hasLead)
        {
            UmbfyTextStyle lead = o.LeadStyle ?? new UmbfyTextStyle("p");
            sb.Append(lead.Open(o.LeadClass));
            sb.Append(o.LeadIsEncoded ? o.LeadHtml : E(o.LeadHtml));
            sb.Append(lead.Close());
        }

        if (!string.IsNullOrWhiteSpace(o.HeaderClass))
        {
            sb.Append("</header>");
        }

        return sb.ToString();
    }

    /// <summary>Heading chrome only (eyebrow + title), for Hero and custom layouts.</summary>
    public static string RenderChrome(HeadingValue heading, Options? options = null)
    {
        Options o = options ?? new Options(HeaderClass: null);
        StringBuilder sb = new();
        AppendChrome(sb, heading, o);
        return sb.ToString();
    }

    private static void AppendChrome(StringBuilder sb, HeadingValue heading, Options o)
    {
        bool hasTitle = !string.IsNullOrWhiteSpace(heading.Text);
        if (!heading.ShowsEyebrow && !hasTitle)
        {
            return;
        }

        string block = string.Join(
            ' ',
            new[]
            {
                o.BlockClass,
                heading.AlignClass,
                heading.WeightClass,
                heading.LineClass,
                heading.LineWidthClass,
            }.Where(static s => !string.IsNullOrWhiteSpace(s)));

        sb.Append("<div class=\"").Append(E(block)).Append("\">");

        if (heading.ShowsEyebrow && heading.EyebrowPosition != "bottom")
        {
            AppendEyebrow(sb, heading, o.EyebrowClass);
        }

        if (hasTitle)
        {
            string tag = heading.Element is "p" || heading.Level is < 1 or > 6
                ? (heading.Element == "p" ? "p" : "h2")
                : heading.Element;
            if (o.HeadingStyle is { } style)
            {
                sb.Append(style.Open(o.HeadingClass)).Append(E(heading.Text)).Append(style.Close());
            }
            else
            {
                sb.Append('<').Append(tag).Append(" class=\"").Append(E(o.HeadingClass)).Append("\">")
                    .Append(E(heading.Text))
                    .Append("</").Append(tag).Append('>');
            }
        }

        if (heading.ShowsEyebrow && heading.EyebrowPosition == "bottom")
        {
            AppendEyebrow(sb, heading, o.EyebrowClass);
        }

        sb.Append("</div>");
    }

    private static void AppendEyebrow(StringBuilder sb, HeadingValue heading, string eyebrowClass)
    {
        sb.Append("<p class=\"").Append(E(eyebrowClass)).Append(' ').Append(E(heading.EyebrowAlignClass)).Append("\">")
            .Append(E(heading.Eyebrow)).Append("</p>");
    }

    /// <summary>
    /// Heading of a form-style block (Contact Form, Newsletter, Search Results). Plain text keeps the block's own
    /// markup; an eyebrow, line, weight or alignment from the Heading editor renders the shared heading chrome.
    /// The heading's element (h1–h6, p) applies when no Heading Style overrides it.
    /// </summary>
    public static string RenderBlockHeading(HeadingValue heading, UmbfyTextStyle? style, string headingClass)
    {
        if (string.IsNullOrWhiteSpace(heading.Text))
        {
            return string.Empty;
        }

        if (heading.HasChrome)
        {
            return RenderChrome(heading, new Options(HeadingClass: headingClass, HeadingStyle: style, HeaderClass: null));
        }

        UmbfyTextStyle tag = style ?? new UmbfyTextStyle(heading.Level is >= 1 and <= 6 || heading.Element == "p" ? heading.Element : "h2");
        return tag.Open(headingClass) + E(heading.Text) + tag.Close();
    }

    /// <summary>
    /// A heading set to follow the section (the default, and pre-0.87 values left at "start") takes the section's
    /// text alignment, so a heading in a centred section is centred instead of sitting left inside a centred box.
    /// Left, Centre or Right chosen in the heading editor win.
    /// </summary>
    public static HeadingValue FollowSection(HeadingValue heading, string? sectionAlign) =>
        heading.FollowsSection && sectionAlign is "center" or "end"
            ? heading with { EyebrowAlign = sectionAlign }
            : heading;

    /// <summary>Text alignment ("start", "center", "end") from a block's utility classes, or null.</summary>
    public static string? SectionAlign(string? cssClasses)
    {
        foreach (string cls in (cssClasses ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (cls is "umbfy-text-start" or "umbfy-text-center" or "umbfy-text-end")
            {
                return cls["umbfy-text-".Length..];
            }
        }

        return null;
    }

    /// <summary>Builds a <see cref="HeadingValue"/> from legacy string fields (tests / older models).</summary>
    public static HeadingValue FromParts(string? text, int level = 2, string? eyebrow = null) =>
        new(
            (text ?? string.Empty).Trim(),
            level is >= 1 and <= 6 ? "h" + level : "h2",
            string.IsNullOrWhiteSpace(eyebrow) ? null : eyebrow.Trim());

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
