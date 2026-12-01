using Microsoft.AspNetCore.Razor.TagHelpers;

namespace UMBFY.Ecosystem.Ui.TagHelpers;

/// <summary>
/// Renders a status badge: <c>&lt;ui-status value="PastDue" /&gt;</c> shows "Past due" in the warning tone.
/// <see cref="Label"/> overrides the text and <see cref="Tone"/> (<c>ok</c>, <c>info</c>, <c>warn</c>, <c>danger</c>,
/// <c>neutral</c>) overrides the colour when a status means something different on a particular page.
/// </summary>
[HtmlTargetElement("ui-status", TagStructure = TagStructure.WithoutEndTag)]
public sealed class StatusTagHelper : TagHelper
{
    public string? Value { get; set; }

    public string? Label { get; set; }

    public string? Tone { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);

        string text = !string.IsNullOrWhiteSpace(Label)
            ? Label
            : string.IsNullOrWhiteSpace(Value) ? "Unknown" : UiFormat.Humanize(Value.Trim());
        string tone = string.IsNullOrWhiteSpace(Tone) ? UiStatus.Tone(Value) : Tone;

        output.TagName = "span";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("class", "status-badge status-" + tone);
        output.Content.SetContent(text);
    }
}
