using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.FileProviders;

namespace UMBFY.Ecosystem.Ui.TagHelpers;

/// <summary>
/// Renders <c>&lt;ui-brand-mark /&gt;</c> as the UMBFY hexagon, inline.
/// </summary>
/// <remarks>
/// Inline rather than <c>&lt;img src&gt;</c> because the mark is two-tone: the hexagon keeps the brand
/// teal, and the inner glyph is <c>currentColor</c> so it stays legible on the dark sidebar and auth
/// panel as well as on white. An SVG loaded through <c>img</c> renders in its own document and has no
/// <c>currentColor</c> to inherit, so it would go black on black there.
///
/// The file is read once and cached: it is a build asset, not user content.
/// </remarks>
[HtmlTargetElement("ui-brand-mark", TagStructure = TagStructure.WithoutEndTag)]
public sealed class BrandMarkTagHelper : TagHelper
{
    private const string AssetPath = "brand/umbfy-mark.svg";

    private static readonly Regex SvgOpenTag = new(@"<svg\b[^>]*>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static string? _cached;

    private readonly IWebHostEnvironment _environment;

    public BrandMarkTagHelper(IWebHostEnvironment environment) => _environment = environment;

    /// <summary>Extra classes for the rendered <c>svg</c>.</summary>
    public string? Class { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);

        string markup = _cached ??= Load(_environment);
        if (markup.Length == 0)
        {
            // The asset is missing from the build. Render nothing rather than a broken graphic; the
            // brand name beside it still identifies the product.
            output.SuppressOutput();
            return;
        }

        string classes = string.IsNullOrWhiteSpace(Class) ? "ui-brand-mark" : "ui-brand-mark " + Class;
        output.TagName = null;
        output.Content.SetHtmlContent(
            SvgOpenTag.Replace(
                markup,
                match => match.Value[..^1] + $" class=\"{classes}\" aria-hidden=\"true\" focusable=\"false\">",
                1));
    }

    private static string Load(IWebHostEnvironment environment)
    {
        IFileInfo file = environment.WebRootFileProvider.GetFileInfo("/_content/UMBFY.Ecosystem.Ui/" + AssetPath);
        if (!file.Exists)
        {
            return string.Empty;
        }

        using Stream stream = file.CreateReadStream();
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }
}
