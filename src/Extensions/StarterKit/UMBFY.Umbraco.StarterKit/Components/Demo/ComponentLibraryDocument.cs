using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Components.Demo;

/// <summary>
/// Builds a self-contained HTML page that renders every registered block/component variant
/// with sample content — used by CleanHost QA and local demos.
/// </summary>
public interface IComponentLibraryDocument
{
    Task<string> RenderHtmlAsync(string? themeId = null, CancellationToken cancellationToken = default);

    /// <summary>One component with every supported variant — used for per-component QA pages.</summary>
    Task<string?> RenderComponentPageHtmlAsync(string componentId, string? themeId = null, CancellationToken cancellationToken = default);

    /// <summary>SK-NEXT-01: one component (optional variant) as a self-contained HTML document for playground iframes.</summary>
    Task<string?> RenderComponentHtmlAsync(string componentId, string? variantId = null, string? themeId = null, CancellationToken cancellationToken = default);

    IReadOnlyList<(string ComponentId, string VariantId)> ExpectedVariants();
}

public sealed class ComponentLibraryDocument : IComponentLibraryDocument
{
    private static readonly string DemoSvg =
        "data:image/svg+xml," + Uri.EscapeDataString(
            """<svg xmlns="http://www.w3.org/2000/svg" width="640" height="360" viewBox="0 0 640 360"><rect width="640" height="360" fill="#E2E8F0"/><rect x="40" y="40" width="240" height="160" rx="16" fill="#94A3B8"/><circle cx="480" cy="120" r="56" fill="#64748B"/><text x="40" y="280" font-family="system-ui,sans-serif" font-size="28" fill="#334155">UMBFY demo</text></svg>""");

    private readonly IMarketingMarkupRenderer _marketing;
    private readonly IFoundationMarkupRenderer _foundation;
    private readonly IFoundationComponentRenderer _foundationRenderer;
    private readonly IComponentVariantResolver _variants;
    private readonly IThemeInheritanceResolver _inheritance;
    private readonly IThemeCssCompiler _css;
    private readonly IButtonGroupResolver _buttons;

    public ComponentLibraryDocument(
        IMarketingMarkupRenderer marketing,
        IFoundationMarkupRenderer foundation,
        IFoundationComponentRenderer foundationRenderer,
        IComponentVariantResolver variants,
        IThemeInheritanceResolver inheritance,
        IThemeCssCompiler css,
        IButtonGroupResolver buttons)
    {
        _marketing = marketing;
        _foundation = foundation;
        _foundationRenderer = foundationRenderer;
        _variants = variants;
        _inheritance = inheritance;
        _css = css;
        _buttons = buttons;
    }

    public IReadOnlyList<(string ComponentId, string VariantId)> ExpectedVariants() =>
        Catalog().SelectMany(c => c.SupportedVariants.Select(v => (c.Id, v.Id))).ToArray();

    public async Task<string?> RenderComponentPageHtmlAsync(
        string componentId,
        string? themeId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(componentId))
        {
            return null;
        }

        IComponentDescriptor? component = Catalog()
            .FirstOrDefault(c => string.Equals(c.Id, componentId.Trim(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(ComponentKey(c), componentId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (component is null)
        {
            return null;
        }

        string theme = string.IsNullOrWhiteSpace(themeId) ? StarterKitConstants.DefaultThemeId : themeId.Trim();
        EffectiveTheme effective = _inheritance.ResolveEffective(theme);
        CssCompilationResult compiled = _css.Compile(effective);
        UmbfyButtonGroup cta = SampleButtons();
        string key = ComponentKey(component);

        StringBuilder body = new();
        body.Append("<nav class=\"lib-nav\" aria-label=\"Component pages\"><ol>");
        body.Append("<li><a href=\"/__umbfy/validation/component-library\">All components</a></li>");
        foreach (IComponentDescriptor entry in Catalog())
        {
            string entryKey = ComponentKey(entry);
            string href = "/__umbfy/validation/component-library/" + Uri.EscapeDataString(entry.Id);
            body.Append("<li><a href=\"").Append(WebUtility.HtmlEncode(href)).Append("\"");
            if (string.Equals(entry.Id, component.Id, StringComparison.Ordinal))
            {
                body.Append(" aria-current=\"page\"");
            }

            body.Append('>').Append(WebUtility.HtmlEncode(entry.Name)).Append(" <span>(")
                .Append(entry.SupportedVariants.Count).Append(")</span></a></li>");
        }

        body.Append("</ol></nav>");
        body.Append("<section class=\"lib-group\" id=\"lib-").Append(WebUtility.HtmlEncode(key)).Append("\">");
        body.Append("<header class=\"lib-group__head\"><h2>").Append(WebUtility.HtmlEncode(component.Name))
            .Append("</h2><p class=\"lib-meta\">").Append(WebUtility.HtmlEncode(component.Id))
            .Append(" · ").Append(component.SupportedVariants.Count).Append(" variants</p></header>");

        foreach (ComponentVariant variant in component.SupportedVariants)
        {
            ComponentVariant resolved = _variants.Resolve(component, variant.Id);
            body.Append("<article class=\"lib-variant\" id=\"lib-")
                .Append(WebUtility.HtmlEncode(key)).Append('-')
                .Append(WebUtility.HtmlEncode(resolved.Id)).Append("\">");
            body.Append("<h3 class=\"lib-variant__title\"><code>")
                .Append(WebUtility.HtmlEncode(resolved.Id)).Append("</code> — ")
                .Append(WebUtility.HtmlEncode(resolved.Name)).Append("</h3>");
            if (!string.IsNullOrWhiteSpace(resolved.Description))
            {
                body.Append("<p class=\"lib-variant__desc\">")
                    .Append(WebUtility.HtmlEncode(resolved.Description)).Append("</p>");
            }

            body.Append(await RenderVariantAsync(component, resolved, theme, cta, cancellationToken)
                .ConfigureAwait(false));
            body.Append("</article>");
        }

        body.Append("</section>");
        body.Append(_marketing.RenderTabsScriptTag());
        body.Append(_marketing.RenderCountdownScriptTag());
        body.Append(_foundation.RenderMobileNavScriptTag());

        StringBuilder html = new();
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"/>")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"/>")
            .Append("<title>").Append(WebUtility.HtmlEncode(component.Name))
            .Append(" — UMBFY Component Library</title>");
        html.Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-site.css") + "\"/>")
            .Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-icons.css") + "\"/>")
            .Append("<style>\n").Append(compiled.Css).Append('\n')
            .Append("""
:root { color-scheme: light; }
body { margin: 0; font-family: var(--umbfy-font-body, system-ui, sans-serif); background: #f8fafc; color: #0f172a; }
.lib-banner { padding: 1.5rem clamp(1rem, 3vw, 2.5rem); background: #0f172a; color: #f8fafc; }
.lib-banner h1 { margin: 0 0 .35rem; font-size: clamp(1.5rem, 2vw, 2rem); }
.lib-banner p { margin: 0; opacity: .85; max-width: 52rem; }
.lib-nav { position: sticky; top: 0; z-index: 20; background: #fff; border-bottom: 1px solid #e2e8f0; padding: .75rem 1rem; overflow-x: auto; }
.lib-nav ol { display: flex; gap: .75rem; list-style: none; margin: 0; padding: 0; white-space: nowrap; }
.lib-nav a { color: #1e293b; text-decoration: none; font-size: .875rem; }
.lib-nav a[aria-current="page"] { font-weight: 600; color: #0f172a; text-decoration: underline; }
.lib-nav span { color: #64748b; }
.lib-group { padding: 2rem clamp(1rem, 3vw, 2.5rem); }
.lib-group__head { margin-bottom: 1.25rem; }
.lib-group__head h2 { margin: 0 0 .25rem; }
.lib-meta { margin: 0; color: #64748b; font-size: .875rem; }
.lib-variant { margin: 1.5rem 0 2.5rem; padding: 1rem; background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; }
.lib-variant__title { margin: 0 0 .35rem; font-size: 1rem; }
.lib-variant__desc { margin: 0 0 1rem; color: #475569; font-size: .9rem; }
.lib-variant code { background: #f1f5f9; padding: .1rem .35rem; border-radius: 4px; }
</style></head><body>
""");
        html.Append("<header class=\"lib-banner\"><h1>")
            .Append(WebUtility.HtmlEncode(component.Name))
            .Append("</h1><p>All ")
            .Append(component.SupportedVariants.Count)
            .Append(" variants with sample content. Theme: ")
            .Append(WebUtility.HtmlEncode(theme))
            .Append(".</p></header>");
        html.Append(body);
        html.Append("</body></html>");
        return html.ToString();
    }

    public async Task<string?> RenderComponentHtmlAsync(
        string componentId,
        string? variantId = null,
        string? themeId = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(componentId))
        {
            return null;
        }

        IComponentDescriptor? component = Catalog()
            .FirstOrDefault(c => string.Equals(c.Id, componentId.Trim(), StringComparison.OrdinalIgnoreCase));
        if (component is null)
        {
            return null;
        }

        string theme = string.IsNullOrWhiteSpace(themeId) ? StarterKitConstants.DefaultThemeId : themeId.Trim();
        EffectiveTheme effective = _inheritance.ResolveEffective(theme);
        // Token CSS only — umbfy-site.css owns component chrome. Re-emitting component contracts
        // after the site stylesheet crushed Hero padding back to space-6 in playground iframes.
        CssCompilationResult compiled = _css.Compile(
            effective,
            new ThemeCssCompileOptions(IncludeComponentContracts: false, Minify: false));
        UmbfyButtonGroup cta = SampleButtons();

        ComponentVariant resolved = _variants.Resolve(component, variantId);
        string markup = await RenderVariantAsync(component, resolved, theme, cta, cancellationToken).ConfigureAwait(false);

        StringBuilder html = new();
        html.Append("<!doctype html><html lang=\"en\" data-umbfy-theme=\"")
            .Append(WebUtility.HtmlEncode(theme))
            .Append("\"><head><meta charset=\"utf-8\"/>")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"/>")
            .Append("<base href=\"/\"/>")
            .Append("<title>").Append(WebUtility.HtmlEncode(component.Name)).Append(" preview</title>");
        // Design tokens first…
        html.Append("<style>\n").Append(compiled.Css).Append('\n')
            .Append("html,body{margin:0;background:#f8fafc;color:var(--umbfy-color-foreground,#0f172a)}")
            .Append("body{padding:1rem;font-family:var(--umbfy-font-body,system-ui,sans-serif)}\n")
            .Append("</style>");
        // …then site chrome last so component layout wins.
        html.Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-site.css") + "\"/>")
            .Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-icons.css") + "\"/>")
            .Append("</head><body class=\"umbfy-site\" data-umbfy-theme=\"")
            .Append(WebUtility.HtmlEncode(theme))
            .Append("\">");
        html.Append(markup);
        html.Append(_marketing.RenderTabsScriptTag());
        html.Append(_marketing.RenderCountdownScriptTag());
        html.Append(_foundation.RenderMobileNavScriptTag());
        // Tell the playground parent the natural height so the iframe is not clipped.
        html.Append("<script>(function(){function s(){var h=Math.max(document.documentElement.scrollHeight,document.body.scrollHeight);")
            .Append("parent.postMessage({type:'umbfy-playground-preview-size',height:h},'*')}s();")
            .Append("addEventListener('load',s);new ResizeObserver(s).observe(document.body)})();</script>");
        html.Append("</body></html>");
        return html.ToString();
    }

    public async Task<string> RenderHtmlAsync(string? themeId = null, CancellationToken cancellationToken = default)
    {
        string theme = string.IsNullOrWhiteSpace(themeId) ? StarterKitConstants.DefaultThemeId : themeId.Trim();
        EffectiveTheme effective = _inheritance.ResolveEffective(theme);
        CssCompilationResult compiled = _css.Compile(effective);
        UmbfyButtonGroup cta = SampleButtons();

        StringBuilder body = new();
        body.Append("<nav class=\"lib-nav\" aria-label=\"Component library\"><ol>");
        foreach (IComponentDescriptor component in Catalog())
        {
            string key = ComponentKey(component);
            string pageHref = "/__umbfy/validation/component-library/" + Uri.EscapeDataString(component.Id);
            body.Append("<li><a href=\"#lib-").Append(WebUtility.HtmlEncode(key)).Append("\">")
                .Append(WebUtility.HtmlEncode(component.Name)).Append(" <span>(")
                .Append(component.SupportedVariants.Count).Append(")</span></a>")
                .Append(" · <a href=\"").Append(WebUtility.HtmlEncode(pageHref))
                .Append("\">page</a></li>");
        }

        body.Append("</ol></nav>");

        foreach (IComponentDescriptor component in Catalog())
        {
            string key = ComponentKey(component);
            body.Append("<section class=\"lib-group\" id=\"lib-").Append(WebUtility.HtmlEncode(key)).Append("\">");
            body.Append("<header class=\"lib-group__head\"><h2>").Append(WebUtility.HtmlEncode(component.Name))
                .Append("</h2><p class=\"lib-meta\">").Append(WebUtility.HtmlEncode(component.Id))
                .Append(" · ").Append(component.SupportedVariants.Count).Append(" variants</p></header>");

            foreach (ComponentVariant variant in component.SupportedVariants)
            {
                ComponentVariant resolved = _variants.Resolve(component, variant.Id);
                body.Append("<article class=\"lib-variant\" id=\"lib-")
                    .Append(WebUtility.HtmlEncode(key)).Append('-')
                    .Append(WebUtility.HtmlEncode(resolved.Id)).Append("\">");
                body.Append("<h3 class=\"lib-variant__title\"><code>")
                    .Append(WebUtility.HtmlEncode(resolved.Id)).Append("</code> — ")
                    .Append(WebUtility.HtmlEncode(resolved.Name)).Append("</h3>");
                if (!string.IsNullOrWhiteSpace(resolved.Description))
                {
                    body.Append("<p class=\"lib-variant__desc\">")
                        .Append(WebUtility.HtmlEncode(resolved.Description)).Append("</p>");
                }

                body.Append(await RenderVariantAsync(component, resolved, theme, cta, cancellationToken)
                    .ConfigureAwait(false));
                body.Append("</article>");
            }

            body.Append("</section>");
        }

        body.Append(_marketing.RenderTabsScriptTag());
        body.Append(_marketing.RenderCountdownScriptTag());
        body.Append(_foundation.RenderMobileNavScriptTag());

        StringBuilder html = new();
        html.Append("<!doctype html><html lang=\"en\"><head><meta charset=\"utf-8\"/>")
            .Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\"/>")
            .Append("<title>UMBFY Component Library</title>");

        html.Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-site.css") + "\"/>")
            .Append("<link rel=\"stylesheet\" href=\"" + StarterKitAssets.Url("umbfy-icons.css") + "\"/>")
            .Append("<style>\n").Append(compiled.Css).Append('\n')
            .Append("""
:root { color-scheme: light; }
body { margin: 0; font-family: var(--umbfy-font-body, system-ui, sans-serif); background: #f8fafc; color: #0f172a; }
.lib-banner { padding: 1.5rem clamp(1rem, 3vw, 2.5rem); background: #0f172a; color: #f8fafc; }
.lib-banner h1 { margin: 0 0 .35rem; font-size: clamp(1.5rem, 2vw, 2rem); }
.lib-banner p { margin: 0; opacity: .85; max-width: 52rem; }
.lib-nav { position: sticky; top: 0; z-index: 20; background: #fff; border-bottom: 1px solid #e2e8f0; padding: .75rem 1rem; overflow-x: auto; }
.lib-nav ol { display: flex; gap: .75rem; list-style: none; margin: 0; padding: 0; white-space: nowrap; }
.lib-nav a { color: #1e293b; text-decoration: none; font-size: .875rem; }
.lib-nav span { color: #64748b; }
.lib-group { padding: 2rem clamp(1rem, 3vw, 2.5rem); border-bottom: 8px solid #e2e8f0; }
.lib-group__head { margin-bottom: 1.25rem; }
.lib-group__head h2 { margin: 0 0 .25rem; }
.lib-meta { margin: 0; color: #64748b; font-size: .875rem; }
.lib-variant { margin: 1.5rem 0 2.5rem; padding: 1rem; background: #fff; border: 1px solid #e2e8f0; border-radius: 12px; }
.lib-variant__title { margin: 0 0 .35rem; font-size: 1rem; }
.lib-variant__desc { margin: 0 0 1rem; color: #475569; font-size: .9rem; }
.lib-variant code { background: #f1f5f9; padding: .1rem .35rem; border-radius: 4px; }
</style></head><body>
""");
        html.Append("<header class=\"lib-banner\"><h1>UMBFY Component Library</h1>")
            .Append("<p>Every registered component variant with sample content. Theme: ")
            .Append(WebUtility.HtmlEncode(theme))
            .Append(". For QA screenshots and editor reference.</p></header>");
        html.Append(body);
        html.Append("</body></html>");
        return html.ToString();
    }

    private async Task<string> RenderVariantAsync(
        IComponentDescriptor component,
        ComponentVariant variant,
        string theme,
        UmbfyButtonGroup cta,
        CancellationToken cancellationToken)
    {
        string css = $"umbfy-component umbfy-component--{ComponentKey(component)} umbfy-component--variant-{variant.Id}";
        if (component.Id == StarterKitConstants.HeroComponentId)
        {
            HeroContent content = new(
                $"Hero · {variant.Name}",
                Eyebrow: "Component library",
                Description: "Sample hero for variant QA.",
                MediaUrl: DemoSvg,
                MediaAlt: "Demo",
                Buttons: cta,
                HeadingLevel: 2);
            (HeroRenderModel hero, _) = await _foundationRenderer
                .BuildHeroAsync(content, variant.Id, ThemeConstants.DefaultSiteScopeId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            return _foundation.RenderHero(hero);
        }

        if (component.Id == StarterKitConstants.HeroSliderComponentId)
        {
            List<string> slides = [];
            foreach (string style in new[] { "centered", "split-left", "background" })
            {
                HeroContent slide = new(
                    $"Hero Slider · {variant.Name} · {slides.Count + 1}",
                    Eyebrow: "Component library",
                    Description: "Every slide is a full Hero.",
                    MediaUrl: style == "centered" ? null : DemoSvg,
                    MediaAlt: "Demo",
                    Buttons: cta,
                    HeadingLevel: 2);
                (HeroRenderModel hero, _) = await _foundationRenderer
                    .BuildHeroAsync(slide, style, ThemeConstants.DefaultSiteScopeId, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                slides.Add(_foundation.RenderHero(hero));
            }

            return _foundation.RenderHeroSlider(new HeroSliderRenderModel(slides, null, variant.Id, theme, css));
        }

        if (component.Id == StarterKitConstants.TextSectionComponentId)
        {
            string align = variant.Id == "centered" ? "center" : "start";
            return $"<section class=\"{WebUtility.HtmlEncode(css)}\" data-umbfy-theme=\"{WebUtility.HtmlEncode(theme)}\" data-umbfy-component=\"text-section\" data-umbfy-variant=\"{WebUtility.HtmlEncode(variant.Id)}\" style=\"padding:1.5rem;text-align:{align}\"><div class=\"umbfy-text-section__inner umbfy-container\"><h2 class=\"umbfy-text-section__heading\">Text Section · {WebUtility.HtmlEncode(variant.Name)}</h2><p class=\"umbfy-text-section__intro\">Sample introduction.</p><div class=\"umbfy-text-section__body\"><p>Body copy for the text section variant.</p></div></div></section>";
        }

        return component.Id switch
        {
            var id when id == StarterKitConstants.FeatureGridComponentId =>
                _marketing.RenderFeatureGrid(new(new FeatureGridContent($"Feature Grid · {variant.Name}", Features(), Description: "Sample features.", Buttons: cta), variant.Id, theme, css)),
            var id when id == StarterKitConstants.CardGridComponentId =>
                _marketing.RenderCardGrid(new(new CardGridContent($"Card Grid · {variant.Name}", Cards(), Description: "Sample cards."), variant.Id, theme, css)),
            var id when id == StarterKitConstants.ContentMediaComponentId =>
                _marketing.RenderContentMedia(new(new ContentMediaContent($"Content + Media · {variant.Name}", RichTextHtml: "<p>Body copy beside or above media.</p>", MediaUrl: DemoSvg, MediaAlt: "Demo", Buttons: cta), variant.Id, theme, css)),
            var id when id == StarterKitConstants.CtaBannerComponentId =>
                _marketing.RenderCtaBanner(new(new CtaBannerContent($"CTA · {variant.Name}", Description: "Primary conversion band.", Buttons: cta, MediaUrl: DemoSvg, MediaAlt: "Product preview"), variant.Id, theme, css)),
            var id when id == StarterKitConstants.FaqAccordionComponentId =>
                _marketing.RenderFaq(new(new FaqAccordionContent($"FAQ · {variant.Name}", Faqs()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.TestimonialsComponentId =>
                _marketing.RenderTestimonials(new(new TestimonialsContent($"Testimonials · {variant.Name}", Quotes()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.StatisticsComponentId =>
                _marketing.RenderStatistics(new(new StatisticsContent($"Statistics · {variant.Name}", Stats()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.LogoCloudComponentId =>
                _marketing.RenderLogoCloud(new(new LogoCloudContent($"Logo Cloud · {variant.Name}", Logos()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.PricingTableComponentId =>
                _marketing.RenderPricing(new(new PricingTableContent($"Pricing · {variant.Name}", Plans(cta)), variant.Id, theme, css)),
            var id when id == StarterKitConstants.ImageGalleryComponentId =>
                _marketing.RenderGallery(new(new ImageGalleryContent($"Gallery · {variant.Name}", Gallery(), EnableLightbox: true), variant.Id, theme, css)),
            var id when id == StarterKitConstants.InstagramFeedComponentId =>
                _marketing.RenderInstagramFeed(new(new InstagramFeedContent(
                    $"Instagram · {variant.Name}",
                    InstagramUsername: "umbfy",
                    Items: InstagramTiles(),
                    Description: "Authorized feed sample (demo tiles).",
                    MaxPosts: 6,
                    ShowCaptions: true,
                    ShowInstagramIcon: true,
                    ShowReels: true,
                    ShowFollowButton: true), variant.Id, theme, css)),
            var id when id == StarterKitConstants.IconListComponentId =>
                _marketing.RenderIconList(new(new IconListContent($"Icon List · {variant.Name}", Features()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.RelatedContentComponentId =>
                _marketing.RenderRelated(new(new RelatedContentSection($"Related · {variant.Name}", Cards()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.VideoEmbedComponentId =>
                _marketing.RenderVideo(new(new VideoEmbedContent($"Video · {variant.Name}", ApprovedVideoProvider.YouTube, EmbedUrl: "https://www.youtube.com/embed/dQw4w9WgXcQ", PosterUrl: DemoSvg, Caption: "Sample embed"), variant.Id, theme, css)),
            var id when id == StarterKitConstants.TabsComponentId =>
                _marketing.RenderTabs(new(new TabsContent($"Tabs · {variant.Name}", Tabs()), variant.Id, theme, css)),
            var id when id == StarterKitConstants.TeamComponentId =>
                _marketing.RenderTeam(new(new TeamContent($"Team · {variant.Name}", Team(), Description: "People behind the product.", Columns: 3), variant.Id, theme, css)),
            var id when id == StarterKitConstants.ProcessComponentId =>
                _marketing.RenderProcess(new(new ProcessContent($"Process · {variant.Name}", Steps(), Description: "How it works."), variant.Id, theme, css)),
            var id when id == StarterKitConstants.CountdownComponentId =>
                _marketing.RenderCountdown(new(new CountdownContent($"Countdown · {variant.Name}", DateTimeOffset.UtcNow.AddDays(42), Description: "Until launch.", ExpiredMessage: "We're live"), variant.Id, theme, css)),
            var id when id == StarterKitConstants.ScheduleComponentId =>
                _marketing.RenderSchedule(new(new ScheduleContent($"Schedule · {variant.Name}", Sessions(), Description: "Event agenda."), variant.Id, theme, css)),
            var id when id == StarterKitConstants.CaseStudyComponentId =>
                _marketing.RenderCaseStudy(new(new CaseStudyContent($"Case Studies · {variant.Name}", CaseStudies(), Description: "Selected work.", Columns: 3), variant.Id, theme, css)),
            var id when id == StarterKitConstants.MapComponentId =>
                _marketing.RenderMap(new(new MapContent(
                    $"Map \u00b7 {variant.Name}",
                    Description: "Where to find us.",
                    LocationName: "UMBFY Studio",
                    Address: ["1 Example Street", "Sample City"],
                    OpeningHours: ["Mon-Fri 9-17"]), variant.Id, theme, css)),
            var id when id == StarterKitConstants.EmbedComponentId =>
                _marketing.RenderEmbed(new(new EmbedContent(
                    $"Embed \u00b7 {variant.Name}",
                    new EmbedSource("https://example.com/embedded", "example.com", null),
                    "Sample embedded page",
                    Description: "Loads only when a visitor asks for it."), variant.Id, theme, css)),
            var id when id == StarterKitConstants.HtmlEmbedComponentId =>
                _marketing.RenderHtmlEmbed(new(new HtmlEmbedContent(
                    $"HTML Embed \u00b7 {variant.Name}",
                    "<p>Sample embedded markup.</p>",
                    "Sample embedded markup",
                    ["example.com"],
                    Description: "Markup an editor pasted, sandboxed."), variant.Id, theme, css)),
            var id when id == StarterKitConstants.SiteMapComponentId =>
                _marketing.RenderSiteMap(new(new SiteMapContent(
                    $"Site Map \u00b7 {variant.Name}",
                    [
                        new SiteMapLink("Home", "/", "The front page", []),
                        new SiteMapLink("Services", "/services/", "What we do",
                        [
                            new SiteMapLink("Design", "/services/design/", null, []),
                            new SiteMapLink("Build", "/services/build/", null, []),
                        ]),
                        new SiteMapLink("Contact", "/contact/", "Get in touch", []),
                    ],
                    Description: "Every page a visitor can reach.",
                    ShowDescriptions: true), variant.Id, theme, css)),
            var id when id == StarterKitConstants.CodeComponentId =>
                _marketing.RenderCode(new(new CodeContent(
                    $"Code \u00b7 {variant.Name}",
                    ["public sealed record Example(string Name);", string.Empty, "Example sample = new(\"UMBFY\");"],
                    Language: "csharp",
                    Description: "A snippet with its own styling.",
                    FileName: "Example.cs",
                    LineNumbers: true), variant.Id, theme, css)),
            _ when IsSiteScoped(component.Id) =>
                $"<div class=\"umbfy-component\" data-umbfy-component=\"{WebUtility.HtmlEncode(ComponentKey(component))}\" data-umbfy-variant=\"{WebUtility.HtmlEncode(variant.Id)}\"><p class=\"lib-meta\">Site-scoped / layout component — configure on Navigation nodes or Block Grid. Variant <code>{WebUtility.HtmlEncode(variant.Id)}</code> ({WebUtility.HtmlEncode(variant.Name)}).</p></div>",
            _ => $"<p class=\"lib-meta\">No markup sample for {WebUtility.HtmlEncode(component.Id)} / {WebUtility.HtmlEncode(variant.Id)}.</p>",
        };
    }

    private static bool IsSiteScoped(string componentId) =>
        componentId is StarterKitConstants.HeaderComponentId
            or StarterKitConstants.FooterComponentId
            or StarterKitConstants.NavigationComponentId
            or StarterKitConstants.BrandingComponentId
            or StarterKitConstants.BreadcrumbsComponentId
            or StarterKitConstants.SocialLinksComponentId
            or StarterKitConstants.ButtonGroupComponentId
            or StarterKitConstants.SectionContainerComponentId
            or StarterKitConstants.ColumnsComponentId;

    private UmbfyButtonGroup SampleButtons() =>
        _buttons.Resolve(
            [
                new UmbfyButtonInput(new UmbfyLinkInput("Primary action", Url: "#"), ButtonStyleValue.Primary()),
                new UmbfyButtonInput(
                    new UmbfyLinkInput("Secondary", Url: "#"),
                    new ButtonStyleValue(
                        StarterKitSchemaVersions.PropertyEditorValue,
                        StyleValueMode.Preset,
                        Variant: "outline",
                        Size: "medium")),
            ],
            ButtonGroupAppearance.CtaDefaults);

    private static IReadOnlyList<FeatureItem> Features() =>
    [
        new("Automations", "Turn steps into workflows.", "bolt", Badge: "New", SortOrder: 0),
        new("Collaboration", "Comment and assign together.", "users", SortOrder: 1),
        new("Dashboards", "Live shareable metrics.", "chart", SortOrder: 2),
    ];

    private static IReadOnlyList<CardItem> Cards() =>
    [
        new("Card one", "Short description.", Eyebrow: "Guide", ImageUrl: DemoSvg, ImageAlt: "One", SortOrder: 0),
        new("Card two", "Another card.", Badge: "Popular", ImageUrl: DemoSvg, ImageAlt: "Two", SortOrder: 1),
        new("Card three", "Third card.", ImageUrl: DemoSvg, ImageAlt: "Three", SortOrder: 2),
    ];

    private static IReadOnlyList<FaqItem> Faqs() =>
    [
        new("Is there a free trial?", "<p>Yes — 14 days on every paid plan.</p>", InitiallyOpen: true, SortOrder: 0),
        new("Can I change plans later?", "<p>Upgrade or downgrade any time.</p>", SortOrder: 1),
        new("Where is data stored?", "<p>In the region you choose at signup.</p>", SortOrder: 2),
    ];

    private static IReadOnlyList<TestimonialItem> Quotes() =>
    [
        new("The clearest starter kit we have used.", "Alex Rivera", "Head of Digital", "Northwind", Rating: 5, SortOrder: 0),
        new("Editors ship pages without developer help.", "Sam Chen", "Marketing Lead", "Contoso", Rating: 5, SortOrder: 1),
        new("Themes and blocks stay consistent.", "Jordan Lee", "Founder", "Fabrikam", Rating: 4, SortOrder: 2),
    ];

    private static IReadOnlyList<StatisticItem> Stats() =>
    [
        new(120, "Websites launched", Suffix: "+", SortOrder: 0),
        new(98, "Client retention", Suffix: "%", SortOrder: 1),
        new(6, "Weeks to launch", Description: "Average", SortOrder: 2),
        new(4.9m, "Average rating", Suffix: "/5", SortOrder: 3),
    ];

    private static IReadOnlyList<LogoItem> Logos() =>
    [
        new("Northwind", SortOrder: 0),
        new("Contoso", SortOrder: 1),
        new("Fabrikam", SortOrder: 2),
        new("Tailwind", SortOrder: 3),
    ];

    private static IReadOnlyList<PricingPlan> Plans(UmbfyButtonGroup cta) =>
    [
        new("Starter", 0, DisplayPriceText: "Free", Features: [new("3 projects"), new("Community support")], Buttons: cta, SortOrder: 0),
        new("Team", 29, BillingPeriod: "month", Highlighted: true, Badge: "Popular", Features: [new("Unlimited projects"), new("SSO")], Buttons: cta, SortOrder: 1),
        new("Business", 99, BillingPeriod: "month", Features: [new("Audit logs"), new("Priority support")], Buttons: cta, SortOrder: 2),
    ];

    private static IReadOnlyList<GalleryItem> Gallery() =>
    [
        new(DemoSvg, "One", "Caption one", SortOrder: 0),
        new(DemoSvg, "Two", "Caption two", SortOrder: 1),
        new(DemoSvg, "Three", "Caption three", SortOrder: 2),
        new(DemoSvg, "Four", SortOrder: 3),
    ];

    private static IReadOnlyList<InstagramFeedTile> InstagramTiles() =>
    [
        new("ig-1", "https://www.instagram.com/p/demo1/", DemoSvg, "Launch day behind the scenes.", IsReel: false),
        new("ig-2", "https://www.instagram.com/reel/demo2/", DemoSvg, "A short product walkthrough.", IsReel: true),
        new("ig-3", "https://www.instagram.com/p/demo3/", DemoSvg, "Studio lighting setup.", IsReel: false),
        new("ig-4", "https://www.instagram.com/p/demo4/", DemoSvg, "Team offsite.", IsReel: false),
        new("ig-5", "https://www.instagram.com/reel/demo5/", null, "Reel without a thumbnail yet.", IsReel: true),
        new("ig-6", "https://www.instagram.com/p/demo6/", DemoSvg, "Customer story highlight with a deliberately long caption that should truncate in the layout.", IsReel: false),
    ];

    private static IReadOnlyList<TabItem> Tabs() =>
    [
        new("Overview", "<p>Overview panel.</p>", SortOrder: 0),
        new("Details", "<p>Details panel.</p>", SortOrder: 1),
        new("FAQ", "<p>FAQ panel.</p>", SortOrder: 2),
    ];

    private static IReadOnlyList<TeamMember> Team() =>
    [
        new("Ada Lovelace", "Engineering", "Builds the product core.", DemoSvg, "Ada Lovelace", SortOrder: 0),
        new("Grace Hopper", "Design", "Leads brand and UI.", DemoSvg, "Grace Hopper", SortOrder: 1),
        new("Alan Turing", "Strategy", "Keeps delivery on track.", DemoSvg, "Alan Turing", SortOrder: 2),
    ];

    private static IReadOnlyList<StepItem> Steps() =>
    [
        new("Discover", "Workshops and goals.", IconKey: "search", SortOrder: 0),
        new("Design", "Prototypes and systems.", IconKey: "layout", SortOrder: 1),
        new("Build", "Ship on Umbraco.", IconKey: "code", SortOrder: 2),
        new("Grow", "Measure and improve.", IconKey: "trending-up", SortOrder: 3),
    ];

    private static IReadOnlyList<ScheduleSession> Sessions() =>
    [
        new("Keynote", Day: "Day one", Time: "09:00 – 09:45", Description: "Opening remarks.", Speaker: "Ada Lovelace", SortOrder: 0),
        new("Workshops", Day: "Day one", Time: "10:00 – 12:00", Description: "Hands-on sessions.", Speaker: "Grace Hopper", SortOrder: 1),
        new("Product demo", Day: "Day two", Time: "11:00 – 11:45", Description: "Live walkthrough.", Speaker: "Alan Turing", SortOrder: 2),
    ];

    private static IReadOnlyList<CaseStudyItem> CaseStudies() =>
    [
        new("Acme relaunch", "Brand site with a 2× enquiry lift.", Category: "Web", Client: "Acme", ImageUrl: DemoSvg, ImageAlt: "Acme", SortOrder: 0),
        new("Globex platform", "Member portal for 40k users.", Category: "Product", Client: "Globex", ImageUrl: DemoSvg, ImageAlt: "Globex", SortOrder: 1),
        new("Contoso store", "Commerce rebuild in six weeks.", Category: "Commerce", Client: "Contoso", ImageUrl: DemoSvg, ImageAlt: "Contoso", SortOrder: 2),
    ];

    private static IEnumerable<IComponentDescriptor> Catalog() =>
    [
        HeroComponent.Instance,
        HeroSliderComponent.Instance,
        TextSectionComponent.Instance,
        FeatureGridComponent.Instance,
        CardGridComponent.Instance,
        ContentMediaComponent.Instance,
        CtaBannerComponent.Instance,
        FaqAccordionComponent.Instance,
        TestimonialsComponent.Instance,
        StatisticsComponent.Instance,
        LogoCloudComponent.Instance,
        PricingTableComponent.Instance,
        ImageGalleryComponent.Instance,
        InstagramFeedComponent.Instance,
        IconListComponent.Instance,
        RelatedContentComponent.Instance,
        VideoEmbedComponent.Instance,
        TabsComponent.Instance,
        TeamComponent.Instance,
        ProcessComponent.Instance,
        CountdownComponent.Instance,
        ScheduleComponent.Instance,
        CaseStudyComponent.Instance,
        HeaderComponent.Instance,
        FooterComponent.Instance,
        NavigationComponent.Instance,
        SectionContainerComponent.Instance,
        ColumnsComponent.Instance,
        ButtonGroupComponent.Instance,
        SocialLinksComponent.Instance,
        BreadcrumbsComponent.Instance,
        BrandingComponent.Instance,

        // 0.104 (#436): previously missing, so the playground showed nothing for them and the render coverage
        // tests skipped them.
        MapComponent.Instance,
        EmbedComponent.Instance,
        HtmlEmbedComponent.Instance,
        SiteMapComponent.Instance,
        CodeBlockComponent.Instance,
    ];

    private static string ComponentKey(IComponentDescriptor component)
    {
        const string prefix = "umbfy.component.";
        return component.Id.StartsWith(prefix, StringComparison.Ordinal)
            ? component.Id[prefix.Length..]
            : component.Id;
    }
}
