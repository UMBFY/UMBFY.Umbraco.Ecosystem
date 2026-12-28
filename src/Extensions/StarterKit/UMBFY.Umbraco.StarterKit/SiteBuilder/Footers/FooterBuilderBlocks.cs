using System.Globalization;
using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>A footer row: its filled columns (already rendered) and how they share the width.</summary>
public sealed record FooterRowRenderModel(
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string GridTemplate,
    IReadOnlyList<string> ColumnsHtml);

/// <summary>Shared by every footer item: its classes (alignment, visibility) and the site's footer content.</summary>
public sealed record FooterItemFrame(string CssClasses, FooterRenderModel Footer);

public sealed record FooterBrandRenderModel(FooterItemFrame Frame, BrandIdentity Brand, bool ShowLogo, string? Tagline);

public sealed record FooterLinksRenderModel(FooterItemFrame Frame, string? Title, string NavigationLabel, IReadOnlyList<UmbfyLink> Links, bool Inline);

public sealed record FooterContactRenderModel(
    FooterItemFrame Frame,
    string? Title,
    bool Large,
    string? Email,
    string? Phone,
    IReadOnlyList<string> Address,
    IReadOnlyList<string> OpeningHours);

public sealed record FooterSocialRenderModel(FooterItemFrame Frame, string? Title, string Style, IReadOnlyList<ResolvedSocialLink> Links);

public sealed record FooterTextRenderModel(FooterItemFrame Frame, string? Title, string Html, bool Statement = false);

public sealed record FooterButtonsRenderModel(FooterItemFrame Frame, UmbfyButtonGroup Buttons);

public sealed record FooterImageRenderModel(FooterItemFrame Frame, UmbfyImage Image, UmbfyLink? Link, string Size);

public sealed record FooterLegalRenderModel(FooterItemFrame Frame, string? Copyright, IReadOnlyList<UmbfyLink> Links)
{
    /// <summary>0.105: the "Designed &amp; developed by UMBFY" line (Settings › Website › Show UMBFY Credit).</summary>
    public bool ShowCredit { get; init; }
}

/// <summary>
/// Footer Builder rows and items (SK-08.6). Items read the site's footer content from
/// <see cref="UmbfyRenderContext.Footer"/>, so they only render inside a custom footer. Every block has its
/// own view folder (<c>Views/Partials/Umbfy/Components/FooterRow/Default.cshtml</c>, <c>FooterBrand/…</c>,
/// …): a site restyles any of them with a Razor file and no package change.
/// </summary>
public sealed class FooterBuilderBlockMapper : IUmbfyBlockMapper
{
    private readonly BlockMappingServices _services;
    private readonly IFoundationMarkupRenderer _foundation;

    public FooterBuilderBlockMapper(BlockMappingServices services, IFoundationMarkupRenderer foundation)
    {
        _services = services;
        _foundation = foundation;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [FooterBuilderAliases.Row, .. FooterBuilderAliases.Items];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        if (context.Render.Footer is not { } footer)
        {
            // Footer blocks only exist in the Footer Layout grid; anywhere else there is no footer content.
            return null;
        }

        return context.ContentTypeAlias == FooterBuilderAliases.Row
            ? MapRow(context)
            : MapItem(context, footer);
    }

    private UmbfyBlockView? MapRow(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden || PublishedValues.Bool(context.Settings, SiteBuilderAliases.HideBlock))
        {
            return null;
        }

        string[] columns = FooterBuilderAliases.ColumnAreas.Select(context.Area).Where(html => !string.IsNullOrWhiteSpace(html)).ToArray();
        if (columns.Length == 0)
        {
            return null;
        }

        IPublishedElement? s = context.Settings;
        string widths = FooterBuilderChoices.Pick(FooterBuilderChoices.ColumnWidths, PublishedValues.Text(s, FooterBuilderAliases.ColumnWidths));
        string valign = FooterBuilderChoices.Pick(FooterBuilderChoices.VerticalAlignments, PublishedValues.Text(s, FooterBuilderAliases.VerticalAlign));
        string phone = FooterBuilderChoices.Pick(FooterBuilderChoices.PhoneLayouts, PublishedValues.Text(s, FooterBuilderAliases.PhoneLayout));

        List<string> classes = ["umbfy-footer-row", "umbfy-footer-row--phone-" + phone, "umbfy-valign-" + valign];
        if (PublishedValues.Bool(s, FooterBuilderAliases.Divider))
        {
            classes.Add("umbfy-footer-row--divider");
        }

        classes.AddRange(look.Classes);
        FooterRowRenderModel model = new(
            string.Join(' ', classes.Distinct(StringComparer.Ordinal)),
            look.InlineStyle,
            look.AnchorId,
            GridTemplate(widths, columns.Length),
            columns);
        return new UmbfyBlockView(null, "FooterRow", "default", model, () => FooterBuilderMarkup.RenderRow(model));
    }

    /// <summary>CSS grid columns for the desktop layout: equal, or one column twice as wide.</summary>
    public static string GridTemplate(string widths, int count)
    {
        const string one = "minmax(0, 1fr)";
        const string two = "minmax(0, 2fr)";
        if (count <= 1)
        {
            return one;
        }

        string[] tracks = Enumerable.Repeat(one, count).ToArray();
        switch (widths)
        {
            case "wide-first":
                tracks[0] = two;
                break;
            case "wide-last":
                tracks[^1] = two;
                break;
            case "wide-middle" when count >= 3:
                for (int i = 1; i < count - 1; i++)
                {
                    tracks[i] = two;
                }

                break;
        }

        return string.Join(' ', tracks);
    }

    private UmbfyBlockView? MapItem(UmbfyBlockContext context, FooterRenderModel footer)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden || PublishedValues.Bool(context.Settings, SiteBuilderAliases.HideBlock))
        {
            return null;
        }

        IPublishedElement c = context.Content;
        string align = FooterBuilderChoices.Pick(FooterBuilderChoices.Alignments, PublishedValues.Text(context.Settings, FooterBuilderAliases.Align));
        string kind = context.ContentTypeAlias["umbfyFooter".Length..].ToLowerInvariant();
        List<string> classes = ["umbfy-footer-item", "umbfy-footer-" + kind, "umbfy-footer-item--" + align];
        classes.AddRange(look.Classes);
        FooterItemFrame frame = new(string.Join(' ', classes.Distinct(StringComparer.Ordinal)), footer);

        switch (context.ContentTypeAlias)
        {
            case FooterBuilderAliases.Brand:
            {
                FooterBrandRenderModel brand = new(frame, footer.Brand, PublishedValues.Bool(c, "showLogo", defaultValue: true), PublishedValues.Text(c, "tagline"));
                return View("FooterBrand", brand, () => FooterBuilderMarkup.RenderBrand(brand));
            }

            case FooterBuilderAliases.Links:
            {
                string? title = PublishedValues.Text(c, "title");
                IPublishedContent? menu = PublishedValues.Content(c, "menu");
                IReadOnlyList<UmbfyLink> links = menu is not null
                    ? UmbfySiteContextFactory.MenuItems(menu)
                        .Where(i => i.Visible && !i.Heading)
                        .Select(i => _services.Links.Resolve(i.Link with { Label = i.Label }))
                        .Where(l => l.CanRender)
                        .ToArray()
                    : _services.Links.ResolveMany(PublishedValues.Links(c, "links")).Where(l => l.CanRender).ToArray();
                if (links.Count == 0)
                {
                    return null;
                }

                bool inline = FooterBuilderChoices.Pick(FooterBuilderChoices.LinkLayouts, PublishedValues.Text(c, "layout")) == "inline";
                FooterLinksRenderModel model = new(frame, title, title ?? (menu is null ? null : PublishedContentCompat.DisplayName(menu)) ?? VisitorTexts.Current[FormTexts.Footer], links, inline);
                return View("FooterLinks", model, () => FooterBuilderMarkup.RenderLinks(model));
            }

            case FooterBuilderAliases.Contact:
            {
                FooterContact? contact = footer.Contact;
                FooterContactRenderModel model = new(
                    frame,
                    PublishedValues.Text(c, "title"),
                    FooterBuilderChoices.Pick(FooterBuilderChoices.ContactStyles, PublishedValues.Text(c, "style")) == "large",
                    PublishedValues.Bool(c, "showEmail", defaultValue: true) ? contact?.Email : null,
                    PublishedValues.Bool(c, "showPhone", defaultValue: true) ? contact?.Phone : null,
                    PublishedValues.Bool(c, "showAddress", defaultValue: true) ? contact?.Address ?? [] : [],
                    PublishedValues.Bool(c, "showHours", defaultValue: true) ? contact?.OpeningHours ?? [] : []);
                if (model.Email is null && model.Phone is null && model.Address.Count == 0 && model.OpeningHours.Count == 0)
                {
                    return null;
                }

                return View("FooterContact", model, () => FooterBuilderMarkup.RenderContact(model));
            }

            case FooterBuilderAliases.Social:
            {
                IReadOnlyList<ResolvedSocialLink> social = footer.SocialLinks.Where(l => l.CanRender).ToArray();
                if (social.Count == 0)
                {
                    return null;
                }

                FooterSocialRenderModel model = new(
                    frame,
                    PublishedValues.Text(c, "title"),
                    FooterBuilderChoices.Pick(FooterBuilderChoices.SocialStyles, PublishedValues.Text(c, "style")),
                    social);
                return View("FooterSocial", model, () => FooterBuilderMarkup.RenderSocial(model, _foundation.RenderSocialLinks(social)));
            }

            case FooterBuilderAliases.Text:
            {
                string html = RichText.Sanitize(PublishedValues.Html(c, "text"));
                string? title = PublishedValues.Text(c, "title");
                if (html.Length == 0 && title is null)
                {
                    return null;
                }

                bool statement = FooterBuilderChoices.Pick(FooterBuilderChoices.TextStyles, PublishedValues.Text(c, "style")) == "statement";
                FooterTextRenderModel model = new(frame, title, html, statement);
                return View("FooterText", model, () => FooterBuilderMarkup.RenderText(model));
            }

            case FooterBuilderAliases.Buttons:
            {
                if (_services.ButtonGroup(c, "buttons", legacyAlias: "-", ButtonGroupAppearance.HeroDefaults) is not { } buttons)
                {
                    return null;
                }

                FooterButtonsRenderModel model = new(frame, buttons);
                return View("FooterButtons", model, () => FooterBuilderMarkup.RenderButtons(model, _foundation.RenderButtonGroup(
                    new UmbfyButtonGroupRenderModel(buttons, ButtonGroupAppearance.HeroDefaults, "umbfy-footer-buttons__group"))));
            }

            case FooterBuilderAliases.Image:
            {
                if (_services.Media.Image(c, "image", PublishedValues.Text(c, "altText")) is not { } image)
                {
                    return null;
                }

                UmbfyLink? link = PublishedValues.Link(c, "link") is { } input ? _services.Links.Resolve(input) : null;
                FooterImageRenderModel model = new(frame, image, link, FooterBuilderChoices.Pick(FooterBuilderChoices.ImageSizes, PublishedValues.Text(c, "size")));
                return View("FooterImage", model, () => FooterBuilderMarkup.RenderImage(model));
            }

            case FooterBuilderAliases.Legal:
            {
                string? copyright = PublishedValues.Bool(c, "showCopyright", defaultValue: true)
                    ? Copyright(PublishedValues.Text(c, "copyright"), footer)
                    : null;
                IReadOnlyList<UmbfyLink> links = PublishedValues.Links(c, "links") is { Count: > 0 } own
                    ? _services.Links.ResolveMany(own).Where(l => l.CanRender).ToArray()
                    : footer.LegalLinks ?? [];
                if (copyright is null && links.Count == 0 && !footer.ShowCredit)
                {
                    return null;
                }

                FooterLegalRenderModel model = new(frame, copyright, links) { ShowCredit = footer.ShowCredit };
                return View("FooterLegal", model, () => FooterBuilderMarkup.RenderLegal(model));
            }

            default:
                return null;
        }
    }

    private static string? Copyright(string? own, FooterRenderModel footer) =>
        own is null
            ? footer.Copyright
            : own.Replace("{year}", DateTime.UtcNow.Year.ToString(CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase)
                .Replace("{siteName}", footer.Brand.TextFallback, StringComparison.OrdinalIgnoreCase);

    private static UmbfyBlockView View(string folder, object model, Func<string> fallback) => new(null, folder, "default", model, fallback);
}

/// <summary>Built-in markup of the Footer Builder blocks (used when a site has no Razor view for them).</summary>
public static class FooterBuilderMarkup
{
    /// <summary>
    /// The custom footer around its rendered rows. Footer Design still applies (background, text, shape,
    /// headings, social style, logo colours): it is the base look that a row's own settings can change.
    /// </summary>
    public static string RenderFooter(FooterRenderModel footer, string rowsHtml)
    {
        StringBuilder sb = new();
        sb.Append("<footer class=\"umbfy-component umbfy-component--footer umbfy-footer--custom");
        foreach (string css in footer.Design?.CssClasses() ?? [])
        {
            sb.Append(' ').Append(E(css));
        }

        sb.Append("\" data-umbfy-component=\"footer\"");
        if (!string.IsNullOrWhiteSpace(footer.ThemeScopeAttribute))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(footer.ThemeScopeAttribute)).Append('"');
        }

        return sb.Append('>').Append(rowsHtml).Append("</footer>").ToString();
    }

    public static string RenderRow(FooterRowRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<div class=\"").Append(E(model.CssClasses)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(E(model.AnchorId)).Append('"');
        }

        string style = "--umbfy-footer-row-cols: " + model.GridTemplate;
        if (!string.IsNullOrWhiteSpace(model.InlineStyle))
        {
            style = model.InlineStyle.TrimEnd().TrimEnd(';') + "; " + style;
        }

        sb.Append(" style=\"").Append(E(style)).Append("\" data-umbfy-component=\"footer-row\">")
            .Append("<div class=\"umbfy-container\"><div class=\"umbfy-footer-row__grid\" data-columns=\"")
            .Append(model.ColumnsHtml.Count.ToString(CultureInfo.InvariantCulture)).Append("\">");
        foreach (string column in model.ColumnsHtml)
        {
            sb.Append("<div class=\"umbfy-footer-row__col\">").Append(column).Append("</div>");
        }

        sb.Append("</div></div></div>");
        return sb.ToString();
    }

    public static string RenderBrand(FooterBrandRenderModel model)
    {
        BrandIdentity brand = model.Brand;
        bool main = model.ShowLogo && !string.IsNullOrWhiteSpace(brand.LogoUrl);
        bool inverse = model.ShowLogo && !string.IsNullOrWhiteSpace(brand.AlternateLogoUrl);
        StringBuilder sb = Open(model.Frame, "div", inverse && main ? " umbfy-footer-brand--pair" : null);
        sb.Append("<a class=\"umbfy-brand umbfy-brand--").Append(E(brand.LogoSize)).Append("\" href=\"").Append(E(brand.HomeUrl ?? "/")).Append("\">");
        string alt = E(brand.AltText ?? brand.TextFallback);
        if (main)
        {
            // Two versions of the logo: the row's background decides which one shows (CSS), and the hidden one
            // is never downloaded (lazy images that are not displayed are not loaded).
            sb.Append("<img class=\"umbfy-brand__logo umbfy-footer-brand__main\" src=\"").Append(E(brand.LogoUrl)).Append("\" alt=\"").Append(alt)
                .Append("\" width=\"160\" height=\"40\" loading=\"lazy\" decoding=\"async\" />");
        }

        if (inverse)
        {
            sb.Append("<img class=\"umbfy-brand__logo umbfy-brand__logo--alt umbfy-footer-brand__inverse\" src=\"").Append(E(brand.AlternateLogoUrl)).Append("\" alt=\"")
                .Append(alt).Append("\" width=\"160\" height=\"40\" loading=\"lazy\" decoding=\"async\" />");
        }

        if ((!main && !inverse || brand.ShowNameWithLogo) && !string.IsNullOrWhiteSpace(brand.TextFallback))
        {
            sb.Append("<span class=\"umbfy-brand__text\">").Append(E(brand.TextFallback)).Append("</span>");
        }

        sb.Append("</a>");
        if (!string.IsNullOrWhiteSpace(model.Tagline))
        {
            sb.Append("<p class=\"umbfy-footer-brand__tagline\">").Append(E(model.Tagline)).Append("</p>");
        }

        return sb.Append("</div>").ToString();
    }

    public static string RenderLinks(FooterLinksRenderModel model)
    {
        StringBuilder sb = Open(model.Frame, "nav", model.Inline ? " umbfy-footer-links--inline" : null, " aria-label=\"" + E(model.NavigationLabel) + "\"");
        Title(sb, model.Title);
        sb.Append("<ul>");
        foreach (UmbfyLink link in model.Links)
        {
            sb.Append("<li>");
            Anchor(sb, link, null);
            sb.Append("</li>");
        }

        return sb.Append("</ul></nav>").ToString();
    }

    public static string RenderContact(FooterContactRenderModel model)
    {
        StringBuilder sb = Open(model.Frame, "div", model.Large ? " umbfy-footer-contact--large" : null);
        Title(sb, model.Title);
        sb.Append("<address>");
        if (model.Large)
        {
            if (model.Email is { } largeEmail && IsEmail(largeEmail))
            {
                sb.Append("<a class=\"umbfy-footer__reach-link umbfy-footer__reach-email\" href=\"mailto:").Append(E(largeEmail)).Append("\">").Append(E(largeEmail)).Append("</a>");
            }

            if (model.Phone is { } largePhone)
            {
                sb.Append("<a class=\"umbfy-footer__reach-link umbfy-footer__reach-phone\" href=\"tel:").Append(E(Tel(largePhone))).Append("\">").Append(E(largePhone)).Append("</a>");
            }
        }

        if (model.Address.Count > 0)
        {
            sb.Append("<p>").Append(string.Join("<br />", model.Address.Select(E))).Append("</p>");
        }

        if (!model.Large)
        {
            if (model.Phone is { } phone)
            {
                sb.Append("<p><a href=\"tel:").Append(E(Tel(phone))).Append("\">").Append(E(phone)).Append("</a></p>");
            }

            if (model.Email is { } email && IsEmail(email))
            {
                sb.Append("<p><a href=\"mailto:").Append(E(email)).Append("\">").Append(E(email)).Append("</a></p>");
            }
        }

        sb.Append("</address>");
        if (model.OpeningHours.Count > 0)
        {
            sb.Append("<p class=\"umbfy-footer__hours\">").Append(string.Join("<br />", model.OpeningHours.Select(E))).Append("</p>");
        }

        return sb.Append("</div>").ToString();
    }

    public static string RenderSocial(FooterSocialRenderModel model, string linksHtml)
    {
        StringBuilder sb = Open(model.Frame, "div", " umbfy-footer-social--" + model.Style);
        Title(sb, model.Title);
        return sb.Append(linksHtml).Append("</div>").ToString();
    }

    public static string RenderText(FooterTextRenderModel model)
    {
        StringBuilder sb = Open(model.Frame, "div", model.Statement ? " umbfy-footer-text--statement" : null);
        if (model.Statement && !string.IsNullOrWhiteSpace(model.Title))
        {
            sb.Append("<h2 class=\"umbfy-footer__statement-heading\">").Append(E(model.Title)).Append("</h2>");
        }
        else
        {
            Title(sb, model.Title);
        }

        if (model.Html.Length > 0)
        {
            sb.Append("<div class=\"umbfy-footer-text__body").Append(model.Statement ? " umbfy-footer__statement-text" : string.Empty).Append("\">")
                .Append(model.Html).Append("</div>");
        }

        return sb.Append("</div>").ToString();
    }

    public static string RenderButtons(FooterButtonsRenderModel model, string buttonsHtml) =>
        Open(model.Frame, "div", null).Append(buttonsHtml).Append("</div>").ToString();

    public static string RenderImage(FooterImageRenderModel model)
    {
        StringBuilder sb = Open(model.Frame, "div", " umbfy-footer-image--" + model.Size);
        string img = "<img src=\"" + E(model.Image.Url) + "\" alt=\"" + E(model.Image.Alt) + "\"" +
                     (model.Image.Width is int w && model.Image.Height is int h ? $" width=\"{w}\" height=\"{h}\"" : string.Empty) +
                     " loading=\"lazy\" decoding=\"async\" />";
        if (model.Link is { CanRender: true } link)
        {
            Anchor(sb, link, img);
        }
        else
        {
            sb.Append(img);
        }

        return sb.Append("</div>").ToString();
    }

    public static string RenderLegal(FooterLegalRenderModel model)
    {
        StringBuilder sb = Open(model.Frame, "div", null);
        if (!string.IsNullOrWhiteSpace(model.Copyright))
        {
            sb.Append("<p class=\"umbfy-footer__copyright\">").Append(E(model.Copyright)).Append("</p>");
        }

        if (model.ShowCredit)
        {
            sb.Append(Components.Rendering.SiteCredit.Html);
        }

        if (model.Links.Count > 0)
        {
            sb.Append("<nav class=\"umbfy-footer__legal\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.Legal)).Append("\"><ul>");
            foreach (UmbfyLink link in model.Links)
            {
                sb.Append("<li>");
                Anchor(sb, link, null);
                sb.Append("</li>");
            }

            sb.Append("</ul></nav>");
        }

        return sb.Append("</div>").ToString();
    }

    private static StringBuilder Open(FooterItemFrame frame, string tag, string? extraClasses, string? attributes = null)
    {
        StringBuilder sb = new();
        sb.Append('<').Append(tag).Append(" class=\"").Append(E(frame.CssClasses)).Append(E(extraClasses)).Append('"');
        if (attributes is not null)
        {
            sb.Append(attributes);
        }

        return sb.Append('>');
    }

    private static void Title(StringBuilder sb, string? title)
    {
        if (!string.IsNullOrWhiteSpace(title))
        {
            sb.Append("<h2 class=\"umbfy-footer__group-title\">").Append(E(title)).Append("</h2>");
        }
    }

    private static void Anchor(StringBuilder sb, UmbfyLink link, string? innerHtml)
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

        sb.Append('>').Append(innerHtml ?? E(link.Label)).Append("</a>");
    }

    private static string Tel(string phone) => new(phone.Where(c => char.IsDigit(c) || c == '+').ToArray());

    private static bool IsEmail(string email) => email.Contains('@', StringComparison.Ordinal) && !email.Any(char.IsWhiteSpace);

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
