using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>Section / column layout model. Area HTML is already rendered (and sanitized per block).</summary>
public sealed record LayoutBlockRenderModel(
    string Kind,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string ThemeScope,
    string LayoutClasses,
    IReadOnlyList<string> AreasHtml);

public sealed record ImageBlockRenderModel(
    UmbfyImage Image,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string? Caption,
    UmbfyLink? Link,
    string AspectRatio,
    bool Rounded);

public sealed record SpacerBlockRenderModel(string Size, bool ShowDivider);

/// <summary>Deterministic markup for Site Builder layout/utility blocks (fallback when no Razor view exists).</summary>
public interface ISiteBuilderMarkupRenderer
{
    string RenderLayout(LayoutBlockRenderModel model);

    string RenderImage(ImageBlockRenderModel model);

    string RenderSpacer(SpacerBlockRenderModel model);
}

public sealed class SiteBuilderMarkupRenderer : ISiteBuilderMarkupRenderer
{
    public string RenderLayout(LayoutBlockRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(model.CssClasses)).Append('"');
        AppendCommon(sb, model.AnchorId, model.InlineStyle);
        sb.Append(" data-umbfy-component=\"").Append(E(model.Kind)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.ThemeScope))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(model.ThemeScope)).Append('"');
        }

        sb.Append("><div class=\"umbfy-container\">");
        if (model.Kind == "section")
        {
            sb.Append("<div class=\"umbfy-stack\">").Append(model.AreasHtml.FirstOrDefault() ?? string.Empty).Append("</div>");
        }
        else
        {
            sb.Append("<div class=\"").Append(E(model.LayoutClasses)).Append("\">");
            foreach (string area in model.AreasHtml)
            {
                sb.Append("<div class=\"umbfy-columns__col umbfy-stack\">").Append(area).Append("</div>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div></section>");
        return sb.ToString();
    }

    public string RenderImage(ImageBlockRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<figure class=\"").Append(E(model.CssClasses)).Append('"');
        AppendCommon(sb, model.AnchorId, model.InlineStyle);
        sb.Append(" data-umbfy-component=\"image\">");

        string img = "<img class=\"umbfy-image__img" + (model.Rounded ? " umbfy-rounded" : string.Empty) +
                     "\" src=\"" + E(model.Image.Url) + "\" alt=\"" + E(model.Image.Alt) + "\"" +
                     (model.Image.Width is int w && model.Image.Height is int h ? $" width=\"{w}\" height=\"{h}\"" : string.Empty) +
                     " loading=\"lazy\" decoding=\"async\" />";
        sb.Append("<div class=\"umbfy-image__frame umbfy-ratio-").Append(E(model.AspectRatio)).Append("\">");
        if (model.Link is { CanRender: true } link)
        {
            sb.Append("<a href=\"").Append(E(link.Href)).Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(E(link.Target)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.Rel))
            {
                sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
            }

            sb.Append('>').Append(img).Append("</a>");
        }
        else
        {
            sb.Append(img);
        }

        sb.Append("</div>");
        if (!string.IsNullOrWhiteSpace(model.Caption))
        {
            sb.Append("<figcaption class=\"umbfy-image__caption\">").Append(E(model.Caption)).Append("</figcaption>");
        }

        sb.Append("</figure>");
        return sb.ToString();
    }

    public string RenderSpacer(SpacerBlockRenderModel model) =>
        "<div class=\"umbfy-block umbfy-spacer umbfy-spacer--" + E(model.Size) + "\" aria-hidden=\"true\">" +
        (model.ShowDivider ? "<hr class=\"umbfy-divider\" />" : string.Empty) + "</div>";

    private static void AppendCommon(StringBuilder sb, string? anchor, string? style)
    {
        if (!string.IsNullOrWhiteSpace(anchor))
        {
            sb.Append(" id=\"").Append(E(anchor)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(style))
        {
            sb.Append(" style=\"").Append(E(style)).Append('"');
        }
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

/// <summary>Section, Two Columns and Three Columns layout blocks (Block Grid areas).</summary>
public sealed class LayoutBlockMapper : IUmbfyBlockMapper
{
    private static readonly HashSet<string> Ratios = new(StringComparer.OrdinalIgnoreCase)
    {
        "50-50", "33-67", "67-33", "25-75", "75-25",
    };

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;

    public LayoutBlockMapper(BlockMappingServices services, ISiteBuilderMarkupRenderer markup)
    {
        _services = services;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } =
    [
        SiteBuilderAliases.SectionBlock,
        SiteBuilderAliases.TwoColumnsBlock,
        SiteBuilderAliases.ThreeColumnsBlock,
    ];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden)
        {
            return null;
        }

        IPublishedElement? s = context.Settings;
        (string kind, string folder, string[] areas) = context.ContentTypeAlias switch
        {
            SiteBuilderAliases.TwoColumnsBlock => ("two-columns", "TwoColumns", new[] { SiteBuilderAliases.AreaLeft, SiteBuilderAliases.AreaRight }),
            SiteBuilderAliases.ThreeColumnsBlock => ("three-columns", "ThreeColumns", new[] { SiteBuilderAliases.AreaFirst, SiteBuilderAliases.AreaSecond, SiteBuilderAliases.AreaThird }),
            _ => ("section", "Section", new[] { SiteBuilderAliases.AreaContent }),
        };

        string[] html = areas.Select(context.Area).ToArray();
        if (html.All(string.IsNullOrWhiteSpace) && !context.Render.IsPreview)
        {
            return null;
        }

        List<string> layout = ["umbfy-columns", "umbfy-columns--" + areas.Length];
        if (kind == "two-columns")
        {
            string ratio = PublishedValues.Text(s, "ratio") ?? "50-50";
            layout.Add("umbfy-columns--" + (Ratios.Contains(ratio) ? ratio : "50-50"));
        }

        string valign = PublishedValues.Text(s, "verticalAlign")?.ToLowerInvariant() ?? "start";
        layout.Add("umbfy-valign-" + (valign is "start" or "center" or "end" or "stretch" ? valign : "start"));
        if (PublishedValues.Bool(s, "reverseOnMobile"))
        {
            layout.Add("umbfy-columns--reverse-mobile");
        }

        LayoutBlockRenderModel model = new(
            kind,
            BlockMappingServices.CssClasses(kind, look, "umbfy-layout"),
            look.InlineStyle,
            look.AnchorId,
            context.Render.ThemeScope,
            string.Join(' ', layout),
            html);

        return new UmbfyBlockView(null, folder, "default", model, () => _markup.RenderLayout(model));
    }
}

/// <summary>Image and Spacer utility blocks.</summary>
public sealed class UtilityBlockMapper : IUmbfyBlockMapper
{
    private static readonly HashSet<string> AspectRatios = new(StringComparer.OrdinalIgnoreCase)
    {
        "auto", "1-1", "4-3", "3-2", "16-9", "21-9", "3-4",
    };

    private static readonly HashSet<string> SpacerSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        "small", "medium", "large", "extra-large",
    };

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;

    public UtilityBlockMapper(BlockMappingServices services, ISiteBuilderMarkupRenderer markup)
    {
        _services = services;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } =
    [
        SiteBuilderAliases.ImageBlock,
        SiteBuilderAliases.SpacerBlock,
    ];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IPublishedElement c = context.Content;
        if (context.ContentTypeAlias == SiteBuilderAliases.SpacerBlock)
        {
            string size = PublishedValues.Text(c, "size")?.ToLowerInvariant() ?? "medium";
            SpacerBlockRenderModel spacer = new(SpacerSizes.Contains(size) ? size : "medium", PublishedValues.Bool(c, "showDivider"));
            return new UmbfyBlockView(null, "Spacer", "default", spacer, () => _markup.RenderSpacer(spacer));
        }

        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        UmbfyImage? image = _services.Media.Image(c, "image", PublishedValues.Text(c, "altText"));
        if (look.Hidden || image is null)
        {
            return null;
        }

        UmbfyLinkInput? linkInput = PublishedValues.Link(c, "link");
        UmbfyLink? link = linkInput is null ? null : _services.Links.Resolve(linkInput);
        string ratio = PublishedValues.Text(c, "aspectRatio")?.ToLowerInvariant().Replace(':', '-').Replace('/', '-') ?? "auto";

        ImageBlockRenderModel model = new(
            image,
            BlockMappingServices.CssClasses("image", look, "umbfy-image"),
            look.InlineStyle,
            look.AnchorId,
            PublishedValues.Text(c, "caption"),
            link,
            AspectRatios.Contains(ratio) ? ratio : "auto",
            PublishedValues.Bool(c, "rounded"));

        return new UmbfyBlockView(null, "Image", "default", model, () => _markup.RenderImage(model));
    }
}
