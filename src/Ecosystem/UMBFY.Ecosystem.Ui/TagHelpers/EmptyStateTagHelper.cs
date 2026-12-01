using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace UMBFY.Ecosystem.Ui.TagHelpers;

/// <summary>
/// Renders an empty state: <c>&lt;ui-empty icon="inbox" title="No invoices yet" message="…"&gt;actions&lt;/ui-empty&gt;</c>.
/// Child content (typically one or two buttons) is shown under the message. Use <see cref="Level"/> 3 when the
/// empty state sits inside a panel that already has an <c>h2</c>.
/// </summary>
[HtmlTargetElement("ui-empty")]
public sealed class EmptyStateTagHelper : TagHelper
{
    public string Icon { get; set; } = "inbox";

    public string Title { get; set; } = string.Empty;

    public string? Message { get; set; }

    public int Level { get; set; } = 2;

    public bool Compact { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);

        TagHelperContent child = await output.GetChildContentAsync();

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", Compact ? "state-panel state-empty is-compact" : "state-panel state-empty");

        TagBuilder icon = new("span");
        icon.AddCssClass("state-icon");
        icon.InnerHtml.AppendHtml(IconTagHelper.Decorative(ViewContext.HttpContext.Request.PathBase, Icon));
        output.Content.SetHtmlContent(icon);

        TagBuilder heading = new("h" + Math.Clamp(Level, 1, 4).ToString(CultureInfo.InvariantCulture));
        heading.InnerHtml.Append(Title);
        output.Content.AppendHtml(heading);

        if (!string.IsNullOrWhiteSpace(Message))
        {
            TagBuilder message = new("p");
            message.InnerHtml.Append(Message);
            output.Content.AppendHtml(message);
        }

        if (!child.IsEmptyOrWhiteSpace)
        {
            TagBuilder actions = new("div");
            actions.AddCssClass("state-actions");
            actions.InnerHtml.AppendHtml(child);
            output.Content.AppendHtml(actions);
        }
    }
}
