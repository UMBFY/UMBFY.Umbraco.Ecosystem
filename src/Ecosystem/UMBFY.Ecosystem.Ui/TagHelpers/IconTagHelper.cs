using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace UMBFY.Ecosystem.Ui.TagHelpers;

/// <summary>
/// Renders <c>&lt;ui-icon name="key" /&gt;</c> as an inline SVG that references a symbol in the shared sprite.
/// Icons are decorative (<c>aria-hidden</c>) unless a <see cref="Label"/> is given.
/// </summary>
[HtmlTargetElement("ui-icon", TagStructure = TagStructure.WithoutEndTag)]
public sealed class IconTagHelper : TagHelper
{
    public const string SpritePath = "/_content/UMBFY.Ecosystem.Ui/icons.svg";

    public string Name { get; set; } = string.Empty;

    public string? Label { get; set; }

    public string? Class { get; set; }

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = default!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);

        output.TagName = "svg";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", string.IsNullOrWhiteSpace(Class) ? "ui-icon" : "ui-icon " + Class);
        output.Attributes.SetAttribute("viewBox", "0 0 24 24");
        output.Attributes.SetAttribute("focusable", "false");

        if (string.IsNullOrWhiteSpace(Label))
        {
            output.Attributes.SetAttribute("aria-hidden", "true");
        }
        else
        {
            output.Attributes.SetAttribute("role", "img");
            output.Attributes.SetAttribute("aria-label", Label);
        }

        output.Content.SetHtmlContent(Use(ViewContext.HttpContext.Request.PathBase, Name));
    }

    internal static TagBuilder Decorative(PathString pathBase, string name)
    {
        TagBuilder svg = new("svg");
        svg.Attributes["class"] = "ui-icon";
        svg.Attributes["viewBox"] = "0 0 24 24";
        svg.Attributes["focusable"] = "false";
        svg.Attributes["aria-hidden"] = "true";
        svg.InnerHtml.AppendHtml(Use(pathBase, name));
        return svg;
    }

    private static TagBuilder Use(PathString pathBase, string name)
    {
        TagBuilder use = new("use");
        use.Attributes["href"] = pathBase + SpritePath + "#" + name;
        return use;
    }
}
