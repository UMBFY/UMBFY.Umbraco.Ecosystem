using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.VisualEdit;

/// <summary>
/// SK-VE-01: renders ephemeral Block Grid drafts to HTML without saving or publishing.
/// Uses the same Foundation markup + theme resolution as the live site.
/// </summary>
public interface IDraftBlockRenderService
{
    Task<DraftBlockRenderResult> RenderAsync(DraftBlockRenderRequest request, CancellationToken cancellationToken = default);
}

public sealed record DraftBlockRenderRequest(
    string ContentTypeAlias,
    JsonElement? Content,
    JsonElement? Settings,
    string? SiteScopeId = null,
    string? BlockKey = null,
    string? ThemeCss = null,
    long Revision = 0);

public sealed record DraftBlockRenderResult(
    string Html,
    string DocumentHtml,
    string ContentTypeAlias,
    string VariantId,
    long Revision,
    string? ThemeStylesheetHref,
    string? Error = null);

public sealed class DraftBlockRenderService : IDraftBlockRenderService
{
    private static readonly HashSet<string> AllowedAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        ComponentSchemaAliases.HeroContent,
        ComponentSchemaAliases.TextSectionContent,
        ComponentSchemaAliases.FeatureGridContent,
        ComponentSchemaAliases.CardGridContent,
        ComponentSchemaAliases.ContentMediaContent,
        ComponentSchemaAliases.CtaBannerContent,
    };

    private const int MaxPayloadChars = 200_000;

    private readonly IFoundationComponentRenderer _foundation;
    private readonly IFoundationMarkupRenderer _markup;
    private readonly IBlockAppearanceMapper _appearance;
    private readonly IUmbfyMediaResolver _media;

    public DraftBlockRenderService(
        IFoundationComponentRenderer foundation,
        IFoundationMarkupRenderer markup,
        IBlockAppearanceMapper appearance,
        IUmbfyMediaResolver media)
    {
        _foundation = foundation;
        _markup = markup;
        _appearance = appearance;
        _media = media;
    }

    public async Task<DraftBlockRenderResult> RenderAsync(DraftBlockRenderRequest request, CancellationToken cancellationToken = default)
    {
        string alias = (request.ContentTypeAlias ?? string.Empty).Trim();
        if (!AllowedAliases.Contains(alias))
        {
            return Fail(request, "That component type cannot be previewed.");
        }

        if (PayloadTooLarge(request))
        {
            return Fail(request, "The draft payload is too large to preview.");
        }

        try
        {
            if (string.Equals(alias, ComponentSchemaAliases.HeroContent, StringComparison.OrdinalIgnoreCase))
            {
                return await RenderHeroAsync(request, cancellationToken).ConfigureAwait(false);
            }

            string label = alias.StartsWith("umbfy", StringComparison.OrdinalIgnoreCase) && alias.Length > 5
                ? alias[5..]
                : alias;
            string slug = System.Text.RegularExpressions.Regex.Replace(label, "([a-z])([A-Z])", "$1-$2").ToLowerInvariant();
            string html =
                "<section class=\"umbfy-component\" data-umbfy-component=\"" + System.Net.WebUtility.HtmlEncode(slug) + "\"" +
                (string.IsNullOrWhiteSpace(request.BlockKey) ? string.Empty : " data-umbfy-block-key=\"" + System.Net.WebUtility.HtmlEncode(request.BlockKey) + "\"") +
                "><div class=\"umbfy-container\" style=\"padding:2rem 1rem\"><p>Live draft preview for nested fields of this component uses the shared renderer after structural edits. Heading and text still update the Umbraco draft on Apply.</p></div></section>";
            return new DraftBlockRenderResult(
                html,
                WrapDocument(html, request.ThemeCss, null),
                alias,
                "default",
                request.Revision,
                null);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            return Fail(request, "The draft could not be rendered.");
        }
    }

    private async Task<DraftBlockRenderResult> RenderHeroAsync(DraftBlockRenderRequest request, CancellationToken cancellationToken)
    {
        JsonElement content = request.Content ?? default;
        JsonElement settings = request.Settings ?? default;

        HeadingValue heading = content.ValueKind == JsonValueKind.Object && content.TryGetProperty("heading", out JsonElement headingEl)
            ? HeadingValue.Parse(headingEl, "h1")
            : new HeadingValue(string.Empty, "h1");

        string descriptionHtml = RichText.Sanitize(ExtractRichText(content, "description"));
        string? supporting = TextProp(content, "supportingText");

        MediaSourceValue media = new(MediaSourceKind.None);
        if (content.ValueKind == JsonValueKind.Object && content.TryGetProperty("mediaSource", out JsonElement mediaEl))
        {
            media = ParseMediaSource(mediaEl).ResolveUrls(_media);
        }

        string? mediaUrl = media.Kind is MediaSourceKind.Image ? media.Url : media.PosterUrl;
        string? videoUrl = media.Kind is MediaSourceKind.Video ? media.Url : null;
        string? embedUrl = media.Kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo ? media.EmbedUrl : null;

        string? variantRaw = TextProp(settings, "variant") ?? TextProp(content, "variant");
        string variantId = _appearance.ResolveVariant(HeroComponent.Instance, variantRaw);
        if (string.Equals(variantId, "default", StringComparison.OrdinalIgnoreCase))
        {
            variantId = HeroComponent.Instance.DefaultVariantId;
        }

        HeroContent heroContent = new(
            Heading: heading.Text,
            Eyebrow: heading.Eyebrow,
            Description: descriptionHtml,
            SupportingText: supporting,
            MediaUrl: mediaUrl,
            MediaAlt: media.Alt,
            VideoUrl: videoUrl,
            EmbedUrl: embedUrl,
            Buttons: null,
            HeadingLevel: heading.Level is >= 1 and <= 6 ? heading.Level : 1,
            EyebrowPosition: heading.EyebrowPosition,
            EyebrowAlign: heading.EyebrowAlign,
            HeadingWeight: heading.Weight,
            HeadingLine: heading.EffectiveLine,
            HeadingLineWidth: heading.LineWidth,
            MediaKind: media.Kind);

        string siteScope = string.IsNullOrWhiteSpace(request.SiteScopeId) ? "site:default" : request.SiteScopeId.Trim();
        (HeroRenderModel model, _) = await _foundation
            .BuildHeroAsync(heroContent, variantId, siteScope, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        string html = _markup.RenderHero(model);
        if (!string.IsNullOrWhiteSpace(request.BlockKey) && Guid.TryParse(request.BlockKey, out Guid key))
        {
            html = UmbfyBlockRenderer.AnnotateBlockKey(html, key);
        }

        string? themeHref = model.StylesheetUrl;
        return new DraftBlockRenderResult(
            html,
            WrapDocument(html, request.ThemeCss, themeHref),
            ComponentSchemaAliases.HeroContent,
            model.Variant.Id,
            request.Revision,
            themeHref);
    }

    private static MediaSourceValue ParseMediaSource(JsonElement el)
    {
        if (el.ValueKind != JsonValueKind.Object)
        {
            return new MediaSourceValue(MediaSourceKind.None);
        }

        string? kind = el.TryGetProperty("kind", out JsonElement k) ? k.GetString() : null;
        string? url = el.TryGetProperty("url", out JsonElement u) ? u.GetString() : null;
        string? mediaKey = el.TryGetProperty("mediaKey", out JsonElement mk) ? mk.GetString() : null;
        string? alt = el.TryGetProperty("alt", out JsonElement a) ? a.GetString() : null;
        string? posterUrl = el.TryGetProperty("posterUrl", out JsonElement p) ? p.GetString() : null;
        string? embedUrl = el.TryGetProperty("embedUrl", out JsonElement e) ? e.GetString() : null;
        string? posterKey = el.TryGetProperty("posterKey", out JsonElement pk) ? pk.GetString() : null;

        MediaSourceKind parsed = MediaSourceValue.ParseKind(kind);
        Guid? mediaGuid = Guid.TryParse(mediaKey, out Guid mg) && mg != Guid.Empty ? mg : null;
        Guid? posterGuid = Guid.TryParse(posterKey, out Guid pg) && pg != Guid.Empty ? pg : null;

        return new MediaSourceValue(parsed, url, alt, posterUrl, embedUrl, mediaGuid, posterGuid);
    }

    private static string? TextProp(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out JsonElement el))
        {
            return null;
        }

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString()?.Trim(),
            JsonValueKind.Number => el.ToString(),
            _ => null,
        };
    }

    private static string? ExtractRichText(JsonElement content, string alias)
    {
        if (content.ValueKind != JsonValueKind.Object || !content.TryGetProperty(alias, out JsonElement el))
        {
            return null;
        }

        return el.ValueKind switch
        {
            JsonValueKind.String => el.GetString(),
            JsonValueKind.Object when el.TryGetProperty("markup", out JsonElement markup) => markup.GetString(),
            JsonValueKind.Object when el.TryGetProperty("html", out JsonElement html) => html.GetString(),
            _ => null,
        };
    }

    private static bool PayloadTooLarge(DraftBlockRenderRequest request)
    {
        int size = (request.Content?.GetRawText().Length ?? 0) + (request.Settings?.GetRawText().Length ?? 0);
        return size > MaxPayloadChars;
    }

    private static DraftBlockRenderResult Fail(DraftBlockRenderRequest request, string error) =>
        new(string.Empty, string.Empty, request.ContentTypeAlias, "default", request.Revision, null, error);

    internal static string WrapDocument(string bodyHtml, string? themeCss, string? themeHref)
    {
        StringBuilder sb = new();
        sb.Append("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"/>")
          .Append("<meta name=\"robots\" content=\"noindex,nofollow\"/>")
          .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"/>")
          .Append("<link rel=\"stylesheet\" href=\"").Append(StarterKitConstants.StaticAssetsPath).Append("umbfy-site.css\"/>")
          .Append("<link rel=\"stylesheet\" href=\"").Append(StarterKitConstants.StaticAssetsPath).Append("umbfy-icons.css\"/>");
        if (!string.IsNullOrWhiteSpace(themeHref))
        {
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(System.Net.WebUtility.HtmlEncode(themeHref)).Append("\"/>");
        }

        if (!string.IsNullOrWhiteSpace(themeCss))
        {
            sb.Append("<style data-umbfy-theme-css>").Append(themeCss.Replace("</", "<\\/", StringComparison.Ordinal)).Append("</style>");
        }

        sb.Append("<style>")
          .Append("html,body{margin:0;padding:0;background:var(--umbfy-color-page,#fff);color:var(--umbfy-color-text,#111);}")
          .Append("[data-umbfy-ve-selected]{outline:2px solid #3879ff;outline-offset:4px;}")
          .Append("#umbfy-ve-label{position:fixed;z-index:9999;left:12px;top:12px;padding:.35rem .65rem;border-radius:4px;")
          .Append("background:#1b264f;color:#fff;font:600 12px/1.2 system-ui,sans-serif;pointer-events:none;}")
          .Append("</style>")
          .Append("<script>(function(){")
          .Append("function applyPatch(d){")
          .Append("if(!d||typeof d!==\"object\")return;")
          .Append("var root=document.querySelector(\"[data-umbfy-component]\")||document.body;")
          .Append("if(typeof d.headingText===\"string\"){var h=root.querySelector(\".umbfy-heading__text,.umbfy-hero__heading,h1,h2,h3\");if(h)h.textContent=d.headingText;}")
          .Append("if(typeof d.eyebrowText===\"string\"){var e=root.querySelector(\".umbfy-heading__eyebrow,.umbfy-hero__eyebrow\");if(e){e.textContent=d.eyebrowText;e.hidden=!d.eyebrowText;}}")
          .Append("if(typeof d.descriptionHtml===\"string\"){var p=root.querySelector(\".umbfy-hero__description,.umbfy-text-section__body\");if(p)p.innerHTML=d.descriptionHtml;}")
          .Append("}")
          .Append("addEventListener(\"message\",function(e){")
          .Append("if(e.source!==parent||!e.data||typeof e.data.type!==\"string\")return;")
          .Append("if(e.data.type===\"umbfy-theme-preview\"){")
          .Append("var s=document.querySelector(\"style[data-umbfy-theme-css]\");")
          .Append("if(typeof e.data.css===\"string\"){if(!s){s=document.createElement(\"style\");s.setAttribute(\"data-umbfy-theme-css\",\"\");document.head.appendChild(s);}s.textContent=e.data.css;}")
          .Append("return;}")
          .Append("if(e.data.type===\"umbfy-visual-patch\")applyPatch(e.data);")
          .Append("if(e.data.type===\"umbfy-visual-select\"){")
          .Append("document.querySelectorAll(\"[data-umbfy-ve-selected]\").forEach(function(n){n.removeAttribute(\"data-umbfy-ve-selected\");});")
          .Append("var el=document.querySelector(\"[data-umbfy-component]\");if(el){el.setAttribute(\"data-umbfy-ve-selected\",\"1\");")
          .Append("var lab=document.getElementById(\"umbfy-ve-label\")||document.createElement(\"div\");lab.id=\"umbfy-ve-label\";")
          .Append("lab.textContent=e.data.label||\"Selected\";document.body.appendChild(lab);}")
          .Append("}")
          .Append("});")
          .Append("try{parent.postMessage({type:\"umbfy-visual-ready\"},\"*\");}catch(x){}")
          .Append("})();</script></head><body>")
          .Append("<main class=\"umbfy-ve-canvas\">").Append(bodyHtml).Append("</main>")
          .Append("</body></html>");
        return sb.ToString();
    }
}
