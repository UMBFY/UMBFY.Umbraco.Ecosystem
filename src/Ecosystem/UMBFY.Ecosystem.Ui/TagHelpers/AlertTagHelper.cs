using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace UMBFY.Ecosystem.Ui.TagHelpers;

/// <summary>
/// Renders an inline alert: <c>&lt;ui-alert tone="danger" message="@Model.ErrorMessage" /&gt;</c> or
/// <c>&lt;ui-alert tone="info"&gt;…markup…&lt;/ui-alert&gt;</c>. Tones are <c>info</c>, <c>success</c>,
/// <c>warning</c> and <c>danger</c>. Nothing is rendered when the message (or the child content) is blank, so
/// pages don't need their own <c>if</c> around it.
/// </summary>
[HtmlTargetElement("ui-alert")]
public sealed class AlertTagHelper : TagHelper
{
    public string Tone { get; set; } = "info";

    public string? Message { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(output);

        TagBuilder body = new("div");
        body.AddCssClass("alert-body");

        if (context.AllAttributes.ContainsName("message"))
        {
            if (string.IsNullOrWhiteSpace(Message))
            {
                output.SuppressOutput();
                return;
            }

            body.InnerHtml.Append(Message);
        }
        else
        {
            TagHelperContent child = await output.GetChildContentAsync();
            if (child.IsEmptyOrWhiteSpace)
            {
                output.SuppressOutput();
                return;
            }

            body.InnerHtml.AppendHtml(child);
        }

        (string modifier, string icon, string role) = Tone switch
        {
            "success" => ("alert-success", "circle-check", "status"),
            "warning" => ("alert-warning", "alert-triangle", "alert"),
            "danger" => ("alert-danger", "alert-circle", "alert"),
            _ => ("alert-info", "info", "status"),
        };

        string extra = output.Attributes.TryGetAttribute("class", out TagHelperAttribute? existing)
            ? " " + existing.Value
            : string.Empty;

        output.TagName = "div";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "alert " + modifier + extra);
        output.Attributes.SetAttribute("role", role);
        output.Content.SetHtmlContent(IconTagHelper.Decorative(ViewContext.HttpContext.Request.PathBase, icon));
        output.Content.AppendHtml(body);
    }
}
