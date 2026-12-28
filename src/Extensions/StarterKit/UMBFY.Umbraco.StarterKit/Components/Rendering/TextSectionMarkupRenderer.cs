using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// Deterministic HTML renderer for Text Section (used by tests and CMS smoke).
/// Razor partials remain the packaged view strategy for hosts.
/// </summary>
public interface ITextSectionMarkupRenderer
{
    string Render(TextSectionRenderModel model);
}

public sealed class TextSectionMarkupRenderer : ITextSectionMarkupRenderer
{
    private readonly IFoundationMarkupRenderer? _foundation;

    public TextSectionMarkupRenderer()
    {
    }

    public TextSectionMarkupRenderer(IFoundationMarkupRenderer foundation)
    {
        _foundation = foundation;
    }

    public string Render(TextSectionRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        StringBuilder sb = new();
        string align = string.Equals(model.Variant.Id, "centered", StringComparison.OrdinalIgnoreCase)
            ? "center"
            : WebUtility.HtmlEncode(model.Appearance.Alignment);

        sb.Append("<section class=\"")
            .Append(WebUtility.HtmlEncode(model.CssClasses))
            .Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(WebUtility.HtmlEncode(model.AnchorId)).Append('"');
        }

        sb.Append(" data-umbfy-theme=\"")
            .Append(WebUtility.HtmlEncode(model.ThemeScopeAttribute))
            .Append("\" data-umbfy-component=\"text-section\" data-umbfy-variant=\"")
            .Append(WebUtility.HtmlEncode(model.Variant.Id))
            .Append('"');
        if (model.InlineStyle is not null)
        {
            // Site Builder path: appearance already expressed as utility classes + token styles.
            if (model.InlineStyle.Length > 0)
            {
                sb.Append(" style=\"").Append(WebUtility.HtmlEncode(model.InlineStyle)).Append('"');
            }
        }
        else
        {
            sb.Append(" style=\"background:")
                .Append(WebUtility.HtmlEncode(model.Appearance.ResolvedBackgroundCss))
                .Append(";color:")
                .Append(WebUtility.HtmlEncode(model.Appearance.ResolvedTextCss))
                .Append(";padding:")
                .Append(WebUtility.HtmlEncode(model.Appearance.ResolvedPaddingCss))
                .Append(";max-width:")
                .Append(WebUtility.HtmlEncode(model.Appearance.ResolvedContainerCss))
                .Append(";margin-inline:auto;text-align:")
                .Append(align)
                .Append(";\"");
        }

        sb.Append('>');

        sb.Append(model.InlineStyle is null
            ? "<div class=\"umbfy-text-section__inner\">"
            : "<div class=\"umbfy-text-section__inner umbfy-container\">");

        // 0.94 Heading Beside: heading and introduction in one column, the text and buttons in the other.
        // Highlight Box: everything in a tinted panel inside the container (the container keeps its gutters).
        string layout = TextSectionLayout.Normalize(model.Variant.Id);
        // 0.104 (#436): with the intro off there is no heading column, so a split layout would leave one empty.
        bool beside = TextSectionLayout.HeadingBeside(layout) && model.ShowIntro;
        bool box = layout == "highlight";
        if (box)
        {
            sb.Append("<div class=\"umbfy-text-section__box\">");
        }

        if (beside)
        {
            sb.Append("<div class=\"umbfy-text-section__split\"><div class=\"umbfy-text-section__head\">");
        }

        HeadingValue title = HeadingMarkup.FollowSection(
            model.Heading ?? model.Content.ResolvedTitle,
            HeadingMarkup.SectionAlign(model.CssClasses) ?? (model.InlineStyle is null ? align : null));
        string? lead = model.Content.HasIntroduction
            ? WebUtility.HtmlEncode(model.Content.Introduction)
            : null;
        if (model.ShowIntro)
        {
            // Off hides the heading, eyebrow and introduction; the values stay stored and the body is untouched.
            sb.Append(HeadingMarkup.RenderIntro(
                title,
                new HeadingMarkup.Options(
                    HeadingClass: "umbfy-text-section__heading",
                    HeaderClass: null,
                    HeadingStyle: model.HeadingStyle,
                    LeadStyle: model.LeadStyle,
                    LeadClass: "umbfy-text-section__intro",
                    LeadHtml: lead,
                    LeadIsEncoded: true)));
        }

        if (beside)
        {
            sb.Append("</div><div class=\"umbfy-text-section__main\">");
        }

        sb.Append("<div class=\"umbfy-text-section__body\">")
            .Append(model.Content.BodyHtml)
            .Append("</div>");

        if (model.Content.HasButtons)
        {
            if (_foundation is not null)
            {
                sb.Append(_foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(
                    model.Content.Buttons!,
                    ButtonGroupAppearance.SectionDefaults,
                    "umbfy-text-section__actions umbfy-btn-group")));
            }
            else
            {
                AppendButtonsFallback(sb, model.Content.Buttons!);
            }
        }

        if (beside)
        {
            sb.Append("</div></div>");
        }

        if (box)
        {
            sb.Append("</div>");
        }

        AppendOutro(sb, model);
        sb.Append("</div></section>");
        return sb.ToString();
    }

    /// <summary>
    /// 0.104 (#435/#436): the optional closing block under the body. Nothing is written unless the editor turned it
    /// on and filled something in, so a Text Section without an outro renders exactly as before.
    /// </summary>
    private void AppendOutro(StringBuilder sb, TextSectionRenderModel model)
    {
        if (!OutroMarkup.TryOpen(sb, model.Outro, null, model.LeadStyle, HeadingMarkup.SectionAlign(model.CssClasses)))
        {
            return;
        }

        if (model.Outro!.Buttons is { Buttons.Count: > 0 } buttons)
        {
            if (_foundation is not null)
            {
                sb.Append(_foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(
                    buttons,
                    ButtonGroupAppearance.SectionDefaults,
                    "umbfy-btn-group")));
            }
            else
            {
                AppendButtonsFallback(sb, buttons);
            }
        }

        sb.Append(OutroMarkup.CloseTag);
    }

    private static void AppendButtonsFallback(StringBuilder sb, UmbfyButtonGroup group)
    {
        sb.Append("<div class=\"umbfy-text-section__actions\" role=\"group\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.Actions)).Append("\">");
        foreach (UmbfyButton button in group.Buttons.Where(b => b.CanRender))
        {
            UmbfyLink link = button.Link;
            sb.Append("<a class=\"umbfy-btn ")
                .Append(WebUtility.HtmlEncode(button.CssModifier))
                .Append(" umbfy-btn--")
                .Append(WebUtility.HtmlEncode(button.Size))
                .Append("\" href=\"")
                .Append(WebUtility.HtmlEncode(link.Href))
                .Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(WebUtility.HtmlEncode(link.Target)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.Rel))
            {
                sb.Append(" rel=\"").Append(WebUtility.HtmlEncode(link.Rel)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.AriaLabel))
            {
                sb.Append(" aria-label=\"").Append(WebUtility.HtmlEncode(link.AriaLabel)).Append('"');
            }

            sb.Append('>')
                .Append(WebUtility.HtmlEncode(link.Label))
                .Append("</a>");
        }

        sb.Append("</div>");
    }
}
