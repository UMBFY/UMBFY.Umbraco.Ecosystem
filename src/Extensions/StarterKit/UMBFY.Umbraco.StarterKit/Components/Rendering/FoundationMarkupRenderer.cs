using System.Net;
using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

public interface IFoundationMarkupRenderer
{
    string RenderHeader(HeaderRenderModel model);
    string RenderFooter(FooterRenderModel model);
    string RenderHero(HeroRenderModel model);

    string RenderHeroSlider(HeroSliderRenderModel model);
    string RenderNavigation(ResolvedNavigation nav, string? id = null);

    /// <summary>
    /// A navigation landmark with its own accessible name and extra classes (e.g. Menu Design classes). Used by
    /// the Header Builder (SK-08.7); the default keeps custom implementations of this interface compiling.
    /// </summary>
    string RenderNavigation(ResolvedNavigation nav, string? id, string label, string extraClasses) => RenderNavigation(nav, id);
    string RenderBranding(BrandIdentity brand, bool preferAlternate = false, bool darkModeLogo = false);
    string RenderButtonGroup(UmbfyButtonGroupRenderModel model);
    string RenderSocialLinks(IReadOnlyList<ResolvedSocialLink> links);
    string RenderBreadcrumbs(BreadcrumbTrail trail);
    string RenderMobileNavScriptTag();
}

public sealed record HeaderRenderModel(
    BrandIdentity Brand,
    ResolvedNavigation Navigation,
    UmbfyButtonGroup? Cta,
    HeaderConfiguration Configuration,
    string VariantId,
    string ThemeScopeAttribute,
    string CssClasses,
    bool Rtl = false,
    UtilityBarModel? Utility = null,
    bool ShowNavigation = true,
    SiteBuilder.Header.HeaderDesign? Design = null,
    SiteBuilder.Menus.MenuDesign? Menu = null);

/// <summary>Slim bar above the header: contact details and small links.</summary>
public sealed record UtilityBarModel(string? Phone, string? Email, IReadOnlyList<ResolvedNavigationItem> Links)
{
    public bool IsEmpty => Phone is null && Email is null && Links.Count == 0;
}

/// <summary>Call-to-action band shown above the footer.</summary>
public sealed record FooterCta(string? Heading, string? Text, UmbfyButtonGroup? Buttons)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(Heading) && string.IsNullOrWhiteSpace(Text) && Buttons is not { Buttons.Count: > 0 };
}

public sealed record FooterRenderModel(
    BrandIdentity Brand,
    FooterConfiguration Configuration,
    IReadOnlyList<(string Title, IReadOnlyList<Links.UmbfyLink> Links)> LinkGroups,
    IReadOnlyList<ResolvedSocialLink> SocialLinks,
    string? Copyright,
    string VariantId,
    string ThemeScopeAttribute,
    string CssClasses,
    FooterContact? Contact = null,
    FooterCta? Cta = null,
    IReadOnlyList<Links.UmbfyLink>? LegalLinks = null,
    SiteBuilder.Footers.FooterDesign? Design = null,
    string? NewsletterHtml = null)
{
    /// <summary>0.105: the "Designed &amp; developed by UMBFY" line under the copyright.</summary>
    public bool ShowCredit { get; init; }
}

/// <summary>0.105: the footer credit, the same in every footer style and in the Footer Builder's legal row.</summary>
public static class SiteCredit
{
    public const string Url = "https://www.umbfy.com";

    // nofollow: a credit repeated on every page of every client website is the kind of link search engines ask
    // to be marked, so it cannot count against the website or against umbfy.com.
    public const string Html =
        "<p class=\"umbfy-footer__credit\">Designed &amp; developed by <a href=\"" + Url + "\" rel=\"noopener nofollow\">UMBFY</a></p>";
}

/// <summary>Public contact details shown as a footer column (Site Settings › Contact).</summary>
public sealed record FooterContact(
    string? Email,
    string? Phone,
    IReadOnlyList<string> Address,
    IReadOnlyList<string> OpeningHours,
    string Title = "Contact")
{
    public bool IsEmpty => Email is null && Phone is null && Address.Count == 0 && OpeningHours.Count == 0;
}

public sealed class FoundationMarkupRenderer : IFoundationMarkupRenderer
{
    public string RenderHeader(HeaderRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        StringBuilder sb = new();
        string sticky = model.Configuration.Sticky ? " umbfy-header--sticky" : string.Empty;
        string transparent = model.Configuration.Transparent ? " umbfy-header--transparent" : string.Empty;
        string landing = model.ShowNavigation ? string.Empty : " umbfy-header--no-nav";
        string dir = model.Rtl ? " rtl" : string.Empty;
        SiteBuilder.Header.HeaderDesign design = model.Design ?? new SiteBuilder.Header.HeaderDesign();
        string designClasses = HeaderDesignClasses(model, design);
        string? glassStyle = design.InlineStyle();
        sb.Append("<header class=\"")
            .Append(E(model.CssClasses)).Append(sticky).Append(transparent).Append(landing).Append(dir).Append(designClasses)
            .Append("\" data-umbfy-component=\"header\" data-umbfy-variant=\"")
            .Append(E(model.VariantId))
            .Append("\" data-umbfy-theme=\"")
            .Append(E(model.ThemeScopeAttribute))
            .Append('"');
        if (!string.IsNullOrEmpty(glassStyle))
        {
            sb.Append(" style=\"").Append(E(glassStyle)).Append('"');
        }

        sb.Append('>');
        if (model.Utility is { IsEmpty: false } utility)
        {
            sb.Append(RenderUtilityBar(utility));
        }

        sb.Append("<div class=\"umbfy-header__inner umbfy-container\">");
        sb.Append(RenderBranding(model.Brand, darkModeLogo: true));
        if (model.ShowNavigation)
        {
            sb.Append("<button type=\"button\" class=\"umbfy-header__menu-toggle\" aria-expanded=\"false\" aria-controls=\"umbfy-mobile-nav\" data-umbfy-nav-toggle>");
            sb.Append("<span class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.MenuOpen)).Append("</span>");
            sb.Append("<span aria-hidden=\"true\">☰</span></button>");
            string menuClasses = model.Menu is { } menu ? string.Concat(menu.CssClasses().Select(c => " " + c)) : string.Empty;
            sb.Append(NavigationMarkup(SplitForCenteredLogo(model, design), "umbfy-primary-nav", VisitorTexts.Current[FormTexts.PrimaryNavigation], menuClasses));
        }

        if (model.Configuration.ShowCta && model.Cta is { Buttons.Count: > 0 })
        {
            sb.Append(RenderButtonGroup(new UmbfyButtonGroupRenderModel(
                model.Cta, ButtonGroupAppearance.HeroDefaults, "umbfy-header__cta")));
        }

        sb.Append("</div>");
        if (model.ShowNavigation)
        {
            sb.Append("<div id=\"umbfy-mobile-nav\" class=\"umbfy-mobile-nav\" hidden data-umbfy-mobile-nav>");
            // The dropdown layout pushes the page down instead of covering it: a region, not a modal dialog.
            sb.Append(design.MobileLayout == "dropdown"
                ? "<div class=\"umbfy-mobile-nav__panel\" role=\"region\" aria-label=\"" + VisitorTexts.Html(FormTexts.MobileNavigation) + "\">"
                : "<div class=\"umbfy-mobile-nav__panel\" role=\"dialog\" aria-modal=\"true\" aria-label=\"" + VisitorTexts.Html(FormTexts.MobileNavigation) + "\">");
            sb.Append(RenderNavigation(model.Navigation with { DisplayVariant = "mobile" }, "umbfy-mobile-nav-list"));
            if (model.Utility is { Links.Count: > 0 } mobileUtility)
            {
                sb.Append(NavigationMarkup(new ResolvedNavigation(mobileUtility.Links, "mobile", 1, []), "umbfy-mobile-utility", VisitorTexts.Current[FormTexts.SecondaryNavigation]));
            }

            sb.Append("<button type=\"button\" class=\"umbfy-mobile-nav__close\" data-umbfy-nav-close>").Append(VisitorTexts.Html(FormTexts.Close)).Append("</button>");
            sb.Append("</div></div>");
        }

        sb.Append("</header>");
        return sb.ToString();
    }

    /// <summary>Header Design classes (SK-08.4.3), plus structural hints derived from the menu.</summary>
    private static string HeaderDesignClasses(HeaderRenderModel model, SiteBuilder.Header.HeaderDesign design)
    {
        StringBuilder classes = new();
        foreach (string css in design.CssClasses())
        {
            classes.Append(' ').Append(css);
        }

        // Minimal headers show up to four entries; the menu button stays available for the rest.
        if (model.VariantId == "minimal" && model.ShowNavigation && model.Navigation.Items.Count(i => i.CanRender) > MinimalMenuItems)
        {
            classes.Append(" umbfy-header--overflow");
        }

        return classes.ToString();
    }

    internal const int MinimalMenuItems = 4;

    /// <summary>
    /// With the logo in the middle the menu is balanced around it: the first entry of the second half
    /// is marked, and the stylesheet pushes it (and the entries after it) past the logo.
    /// </summary>
    private static ResolvedNavigation SplitForCenteredLogo(HeaderRenderModel model, SiteBuilder.Header.HeaderDesign design)
    {
        // Only an explicit choice: the Split style keeps its original layout.
        if (design.LogoPosition != "center" || model.Navigation.Items.Count(i => i.CanRender) < 2)
        {
            return model.Navigation;
        }

        ResolvedNavigationItem[] items = model.Navigation.Items.Where(i => i.CanRender).ToArray();
        int split = (items.Length + 1) / 2;
        return model.Navigation with
        {
            Items = items.Select((item, i) => i == split ? item with { SplitStart = true } : item).ToArray(),
        };
    }

    private string RenderUtilityBar(UtilityBarModel utility)
    {
        StringBuilder sb = new();
        sb.Append("<div class=\"umbfy-utility\"><div class=\"umbfy-utility__inner umbfy-container\">");
        if (utility.Phone is not null || utility.Email is not null)
        {
            sb.Append("<ul class=\"umbfy-utility__contact\">");
            if (utility.Phone is { } phone)
            {
                sb.Append("<li><a href=\"tel:").Append(E(TelephoneHref(phone))).Append("\"><span data-icon=\"phone\" aria-hidden=\"true\"></span>")
                    .Append(E(phone)).Append("</a></li>");
            }

            if (utility.Email is { } email && IsEmail(email))
            {
                sb.Append("<li><a href=\"mailto:").Append(E(email)).Append("\"><span data-icon=\"mail\" aria-hidden=\"true\"></span>")
                    .Append(E(email)).Append("</a></li>");
            }

            sb.Append("</ul>");
        }

        if (utility.Links.Count > 0)
        {
            sb.Append("<nav class=\"umbfy-utility__nav\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.SecondaryNavigation)).Append("\"><ul>");
            foreach (ResolvedNavigationItem item in utility.Links.Where(i => i.HasLink))
            {
                sb.Append("<li><a href=\"").Append(E(item.Link.Href)).Append('"');
                AppendTargetRel(sb, item.Link);
                sb.Append('>').Append(E(item.Label)).Append("</a></li>");
            }

            sb.Append("</ul></nav>");
        }

        sb.Append("</div></div>");
        return sb.ToString();
    }

    public string RenderFooter(FooterRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        string variant = model.VariantId;
        IReadOnlyList<string> designClasses = model.Design?.CssClasses() ?? [];
        string ctaPlacement = model.Design?.Cta ?? FooterLayouts.DefaultCta(variant);
        StringBuilder sb = new();
        sb.Append("<footer class=\"")
            .Append(E(model.CssClasses));
        foreach (string c in designClasses)
        {
            sb.Append(' ').Append(E(c));
        }

        sb.Append("\" data-umbfy-component=\"footer\" data-umbfy-variant=\"")
            .Append(E(variant))
            .Append("\" data-umbfy-theme=\"")
            .Append(E(model.ThemeScopeAttribute))
            .Append("\">");
        FooterCta? cta = model.Cta is { IsEmpty: false } c0 && FooterLayouts.ShowsCta(variant) ? c0 : null;
        if (cta is not null && ctaPlacement != "inline")
        {
            sb.Append("<section class=\"umbfy-footer__cta\"><div class=\"umbfy-container umbfy-footer__cta-inner\"><div>");
            if (!string.IsNullOrWhiteSpace(cta.Heading))
            {
                sb.Append("<h2 class=\"umbfy-footer__cta-heading\">").Append(E(cta.Heading)).Append("</h2>");
            }

            if (!string.IsNullOrWhiteSpace(cta.Text))
            {
                sb.Append("<p class=\"umbfy-footer__cta-text\">").Append(E(cta.Text)).Append("</p>");
            }

            sb.Append("</div>");
            if (cta.Buttons is { Buttons.Count: > 0 } buttons)
            {
                sb.Append(RenderButtonGroup(new UmbfyButtonGroupRenderModel(buttons, ButtonGroupAppearance.HeroDefaults, "umbfy-footer__cta-actions")));
            }

            sb.Append("</div></section>");
        }

        sb.Append("<div class=\"umbfy-footer__inner umbfy-container\">");
        bool hasContact = model.Contact is { IsEmpty: false };
        bool inlineCta = cta is not null && ctaPlacement == "inline";
        bool reach = hasContact && FooterLayouts.ShowsContactAction(variant) && (model.Contact!.Email is not null || model.Contact.Phone is not null);
        if (inlineCta || reach)
        {
            // Agency: a large statement and a prominent way to get in touch.
            sb.Append("<div class=\"umbfy-footer__lead\">");
            if (inlineCta)
            {
                sb.Append("<div class=\"umbfy-footer__statement\">");
                if (!string.IsNullOrWhiteSpace(cta!.Heading))
                {
                    sb.Append("<h2 class=\"umbfy-footer__statement-heading\">").Append(E(cta.Heading)).Append("</h2>");
                }

                if (!string.IsNullOrWhiteSpace(cta.Text))
                {
                    sb.Append("<p class=\"umbfy-footer__statement-text\">").Append(E(cta.Text)).Append("</p>");
                }

                if (cta.Buttons is { Buttons.Count: > 0 } buttons)
                {
                    sb.Append(RenderButtonGroup(new UmbfyButtonGroupRenderModel(buttons, ButtonGroupAppearance.HeroDefaults, "umbfy-footer__cta-actions")));
                }

                sb.Append("</div>");
            }

            if (reach)
            {
                sb.Append("<div class=\"umbfy-footer__reach\">");
                if (model.Contact!.Email is { } email && IsEmail(email))
                {
                    sb.Append("<a class=\"umbfy-footer__reach-link umbfy-footer__reach-email\" href=\"mailto:").Append(E(email)).Append("\">").Append(E(email)).Append("</a>");
                }

                if (model.Contact.Phone is { } phone)
                {
                    sb.Append("<a class=\"umbfy-footer__reach-link\" href=\"tel:").Append(E(TelephoneHref(phone))).Append("\">").Append(E(phone)).Append("</a>");
                }

                sb.Append("</div>");
            }

            sb.Append("</div>");
        }

        if (FooterLayouts.ShowsBrand(variant))
        {
            sb.Append(RenderBranding(model.Brand, preferAlternate: UsesAlternateFooterLogo(model.Design)));
        }

        IReadOnlyList<(string Title, IReadOnlyList<Links.UmbfyLink> Links)> groups = FooterLayouts.ShowsColumns(variant) ? model.LinkGroups : [];
        bool contactColumn = hasContact && FooterLayouts.ShowsContactColumn(variant);
        if (groups.Count > 0 || contactColumn)
        {
            sb.Append("<div class=\"umbfy-footer__groups\">");
            foreach ((string title, var links) in groups)
            {
                sb.Append("<nav class=\"umbfy-footer__group\" aria-label=\"").Append(E(title)).Append("\">");
                sb.Append("<h2 class=\"umbfy-footer__group-title\">").Append(E(title)).Append("</h2><ul>");
                foreach (var link in links.Where(l => l.CanRender))
                {
                    sb.Append("<li><a href=\"").Append(E(link.Href)).Append('"');
                    AppendTargetRel(sb, link);
                    sb.Append('>').Append(E(link.Label)).Append("</a></li>");
                }

                sb.Append("</ul></nav>");
            }

            if (contactColumn)
            {
                sb.Append(RenderFooterContact(model.Contact!));
            }

            sb.Append("</div>");
        }

        if (!string.IsNullOrEmpty(model.NewsletterHtml) && FooterLayouts.ShowsNewsletter(variant))
        {
            sb.Append("<div class=\"umbfy-footer__newsletter\">").Append(model.NewsletterHtml).Append("</div>");
        }

        if (model.SocialLinks.Count > 0 && FooterLayouts.ShowsSocial(variant))
        {
            sb.Append(RenderSocialLinks(model.SocialLinks));
        }

        IReadOnlyList<Links.UmbfyLink> legal = model.LegalLinks?.Where(l => l.CanRender).ToArray() ?? [];
        string legalLabel = VisitorTexts.Current[FormTexts.Legal];
        if (variant == FooterLayouts.Minimal)
        {
            // Essential links: the legal links, or else the first link column.
            if (legal.Count == 0 && model.LinkGroups.Count > 0)
            {
                legal = model.LinkGroups[0].Links.Where(l => l.CanRender).ToArray();
                legalLabel = string.IsNullOrWhiteSpace(model.LinkGroups[0].Title) ? VisitorTexts.Current[FormTexts.Footer] : model.LinkGroups[0].Title;
            }

            legal = legal.Take(FooterLayouts.MinimalLinks).ToArray();
        }
        else if (variant == FooterLayouts.Campaign)
        {
            legal = legal.Take(FooterLayouts.CampaignLegalLinks).ToArray();
        }

        if (!string.IsNullOrWhiteSpace(model.Copyright) || legal.Count > 0 || model.ShowCredit)
        {
            sb.Append("<div class=\"umbfy-footer__bottom\">");
            if (!string.IsNullOrWhiteSpace(model.Copyright))
            {
                sb.Append("<p class=\"umbfy-footer__copyright\">").Append(E(model.Copyright)).Append("</p>");
            }

            if (model.ShowCredit)
            {
                sb.Append(SiteCredit.Html);
            }

            if (legal.Count > 0)
            {
                sb.Append("<nav class=\"umbfy-footer__legal\" aria-label=\"").Append(E(legalLabel)).Append("\"><ul>");
                foreach (Links.UmbfyLink link in legal)
                {
                    sb.Append("<li><a href=\"").Append(E(link.Href)).Append('"');
                    AppendTargetRel(sb, link);
                    sb.Append('>').Append(E(link.Label)).Append("</a></li>");
                }

                sb.Append("</ul></nav>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div></footer>");
        return sb.ToString();
    }

    private static string RenderFooterContact(FooterContact contact)
    {
        StringBuilder sb = new();
        sb.Append("<div class=\"umbfy-footer__group umbfy-footer__contact\">");
        sb.Append("<h2 class=\"umbfy-footer__group-title\">").Append(E(contact.Title)).Append("</h2><address>");
        if (contact.Address.Count > 0)
        {
            sb.Append("<p>").Append(string.Join("<br />", contact.Address.Select(E))).Append("</p>");
        }

        if (contact.Phone is { } phone)
        {
            sb.Append("<p><a href=\"tel:").Append(E(TelephoneHref(phone))).Append("\">").Append(E(phone)).Append("</a></p>");
        }

        if (contact.Email is { } email && IsEmail(email))
        {
            sb.Append("<p><a href=\"mailto:").Append(E(email)).Append("\">").Append(E(email)).Append("</a></p>");
        }

        sb.Append("</address>");
        if (contact.OpeningHours.Count > 0)
        {
            sb.Append("<p class=\"umbfy-footer__hours\">").Append(string.Join("<br />", contact.OpeningHours.Select(E))).Append("</p>");
        }

        sb.Append("</div>");
        return sb.ToString();
    }

    private static string TelephoneHref(string phone) => new(phone.Where(c => char.IsDigit(c) || c == '+').ToArray());

    private static bool IsEmail(string email) => email.Contains('@', StringComparison.Ordinal) && !email.Any(char.IsWhiteSpace);

    public string RenderHero(HeroRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        // Background + Video Background variants: play file / YouTube / Vimeo as the full-bleed media plane.
        bool videoOverlay = model.Settings.UseOverlay && model.Content.HasVideo;
        bool imageOverlay = model.Settings.UseOverlay && !videoOverlay && !string.IsNullOrWhiteSpace(model.Content.MediaUrl);
        bool appMock = model.Variant.Id == "app-mock";
        // Product Showcase: the copy (supporting line included) reads first, then a wide shot fills the container.
        bool showcase = model.Variant.Id == "showcase";
        // The supporting line belongs to the copy: above the shot (Showcase) or the form card (Split with Form).
        bool supportWithCopy = showcase || model.Content.HasForm;
        // Card / Elevated / Inverted (panel): paint media + colour on the floating panel. Plain or
        // full-width keeps the band (full section). See COMPONENT-MOTION.md §2 / HERO.md.
        bool panelSurface = HeroUsesPanelSurface(model.CssClasses);
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(model.CssClasses));
        if (panelSurface)
        {
            sb.Append(" umbfy-hero--panel-surface");
        }

        if (imageOverlay)
        {
            sb.Append(" umbfy-has-bg-image");
        }

        if (videoOverlay)
        {
            sb.Append(" umbfy-hero--has-video");
        }

        // Content media (image/video) behind text: Style → Background overlay controls the dim layer.
        // Default on when Style has not set one yet so copy stays readable. A Style → Background image gets the
        // same default (0.72): the copy turns light on any background image, so without a dim layer it vanished
        // on a light photo.
        bool styleImage = model.CssClasses.Contains("umbfy-has-bg-image", StringComparison.Ordinal);
        if ((imageOverlay || videoOverlay || styleImage) &&
            !model.CssClasses.Contains("umbfy-has-overlay", StringComparison.Ordinal))
        {
            sb.Append(" umbfy-has-overlay");
        }

        string style = model.InlineStyle ?? string.Empty;
        if (imageOverlay || videoOverlay)
        {
            (string tintClass, style) = TintHeroMedia(model.CssClasses, style);
            sb.Append(tintClass);
        }

        sb.Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(E(model.AnchorId)).Append('"');
        }

        sb.Append(" data-umbfy-component=\"hero\" data-umbfy-variant=\"").Append(E(model.Variant.Id)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.ThemeScopeAttribute))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(model.ThemeScopeAttribute)).Append('"');
        }

        if (imageOverlay && SafeCssUrl(model.Content.MediaUrl) is { } bg)
        {
            style = "background-image:url('" + bg + "');" + style;
        }

        string sectionStyle = style;
        string panelStyle = string.Empty;
        if (panelSurface && style.Length > 0)
        {
            (sectionStyle, panelStyle) = SplitHeroSurfaceStyles(style);
        }

        if (sectionStyle.Length > 0)
        {
            sb.Append(" style=\"").Append(E(sectionStyle)).Append('"');
        }

        sb.Append('>');
        // Full-bleed band: video is a section sibling. Panel surface: video lives inside the card.
        if (videoOverlay && !panelSurface)
        {
            AppendHeroBackgroundVideo(sb, model.Content);
        }

        sb.Append("<div class=\"umbfy-hero__inner umbfy-container umbfy-align-")
            .Append(E(model.Settings.TextAlignment)).Append('"');
        if (panelStyle.Length > 0)
        {
            sb.Append(" style=\"").Append(E(panelStyle)).Append('"');
        }

        sb.Append('>');
        if (videoOverlay && panelSurface)
        {
            AppendHeroBackgroundVideo(sb, model.Content);
        }

        // Shared heading chrome (same composition path as section headers / Text Section).
        string element = model.Content.HeadingIsParagraph ? "p"
            : model.Content.HeadingLevel is >= 1 and <= 6 ? "h" + model.Content.HeadingLevel : "h2";
        // The heading editor's default "start" follows the hero's alignment (see HeadingMarkup.FollowSection).
        HeadingValue heroHeading = HeadingMarkup.FollowSection(
            new HeadingValue(
                model.Content.Heading,
                element,
                model.Content.Eyebrow,
                model.Content.EyebrowPosition,
                model.Content.EyebrowAlign,
                model.Content.HeadingWeight,
                model.Content.HeadingLine,
                model.Content.HeadingLineWidth),
            model.Settings.TextAlignment);
        sb.Append(HeadingMarkup.RenderChrome(
            heroHeading,
            new HeadingMarkup.Options(
                BlockClass: "umbfy-heading umbfy-hero__heading-block",
                HeadingClass: "umbfy-hero__heading",
                EyebrowClass: "umbfy-hero__eyebrow umbfy-eyebrow",
                HeaderClass: null,
                HeadingStyle: model.HeadingStyle)));
        if (!string.IsNullOrWhiteSpace(model.Content.Description))
        {
            // Description is already sanitised HTML (or HTML-encoded plain text from legacy content).
            // Always apply Intro Text Style (LeadStyle) on the wrapper — rich TipTap HTML must not skip it.
            bool rich = model.Content.Description.Contains('<', StringComparison.Ordinal);
            UmbfyTextStyle lead = model.LeadStyle ?? new UmbfyTextStyle(rich ? "div" : "p");
            if (rich)
            {
                // Force a div wrapper so we never nest <p> inside <p> when TipTap emits blocks.
                UmbfyTextStyle wrapper = lead with { Tag = "div" };
                sb.Append(wrapper.Open("umbfy-hero__description umbfy-richtext"))
                    .Append(model.Content.Description)
                    .Append(wrapper.Close());
            }
            else
            {
                sb.Append(lead.Open("umbfy-hero__description")).Append(model.Content.Description).Append(lead.Close());
            }
        }

        if (model.Content.HasButtons)
        {
            sb.Append(RenderButtonGroup(new UmbfyButtonGroupRenderModel(
                model.Content.Buttons!, ButtonGroupAppearance.HeroDefaults, "umbfy-hero__actions")));
        }

        if (supportWithCopy)
        {
            AppendHeroSupport(sb, model.Content);
        }

        if (model.Content.HasForm)
        {
            // A light card on the theme's surface scheme, whatever the hero behind it, so fields always read.
            sb.Append("<div class=\"umbfy-hero__form umbfy-scheme umbfy-scheme--surface\">").Append(model.Content.FormHtml).Append("</div>");
        }
        else if (model.Content.HasMedia && !model.Settings.UseOverlay)
        {
            string loading = model.Settings.PrioritizeImage ? "eager" : "lazy";
            string fetch = model.Settings.PrioritizeImage ? " fetchpriority=\"high\"" : string.Empty;
            sb.Append("<div class=\"umbfy-hero__media umbfy-hero__media--")
                .Append(E(model.Settings.MediaPosition));
            if (appMock)
            {
                sb.Append(" umbfy-hero__media--app-mock");
            }

            sb.Append("\">");
            if (appMock)
            {
                sb.Append("<div class=\"umbfy-hero__device\" aria-hidden=\"true\"></div>");
            }

            if (model.Content.HasEmbed && SafeCssUrl(model.Content.EmbedUrl) is { } embed)
            {
                string title = model.Content.MediaAlt ?? VisitorTexts.Current[FormTexts.Video];
                // Split / centered heroes with embed: autoplay muted (same UX as background), not click-to-play poster.
                if (HeroBackgroundEmbedUrl(embed) is { } autoplayEmbed)
                {
                    AppendHeroEmbedPlayer(sb, autoplayEmbed, title, background: false, SafeCssUrl(model.Content.MediaUrl), model.Content.EmbedWaitsForConsent);
                    AppendHeroVideoControls(sb);
                }
                else
                {
                    sb.Append("<div class=\"umbfy-hero__embed\"><iframe");
                    if (SafeCssUrl(model.Content.MediaUrl) is { } poster)
                    {
                        sb.Append(" srcdoc=\"").Append(E(HeroEmbedPosterDocument(embed, poster, title))).Append('"');
                    }
                    else
                    {
                        sb.Append(" src=\"").Append(E(embed)).Append('"');
                    }

                    sb.Append(" title=\"").Append(E(title))
                        .Append("\" loading=\"lazy\" referrerpolicy=\"strict-origin-when-cross-origin\" allow=\"accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture\" allowfullscreen sandbox=\"allow-scripts allow-same-origin allow-presentation\"></iframe></div>");
                }
            }
            else if (model.Content.HasVideo && SafeCssUrl(model.Content.VideoUrl) is { } inlineVideo)
            {
                sb.Append("<video class=\"umbfy-parallax-target\" autoplay muted loop playsinline preload=\"metadata\"");
                if (SafeCssUrl(model.Content.MediaUrl) is { } poster)
                {
                    sb.Append(" poster=\"").Append(E(poster)).Append('"');
                }

                sb.Append("><source src=\"").Append(E(inlineVideo)).Append("\" type=\"")
                    .Append(inlineVideo.EndsWith(".webm", StringComparison.OrdinalIgnoreCase) ? "video/webm" : "video/mp4")
                    .Append("\"></video>");
                AppendHeroVideoControls(sb);
            }
            else if (!string.IsNullOrWhiteSpace(model.Content.MediaUrl))
            {
                // The real size reserves the right space, so the hero does not jump when a lazy image arrives.
                (int width, int height) = model.Content.MediaSize ?? (960, 640);
                sb.Append("<img src=\"").Append(E(model.Content.MediaUrl)).Append("\" alt=\"")
                    .Append(E(model.Content.MediaAlt ?? string.Empty)).Append('"')
                    .Append(ResponsiveImages.Attributes(model.Content.MediaUrl, showcase ? ResponsiveImages.Full : ResponsiveImages.Half))
                    .Append(" loading=\"").Append(loading).Append('"').Append(fetch)
                    .Append(" width=\"").Append(width).Append("\" height=\"").Append(height).Append("\" />");
            }

            sb.Append("</div>");
        }

        if (!supportWithCopy)
        {
            AppendHeroSupport(sb, model.Content);
        }

        sb.Append("</div></section>");
        return sb.ToString();
    }

    /// <summary>
    /// Slides are ordinary heroes, so the slider adds only the frame and the controls. Without JavaScript the slides
    /// scroll sideways; umbfy-hero-slider.js reveals the controls. The first slide is marked active here, because the
    /// header over the slider reads its colours.
    /// </summary>
    public string RenderHeroSlider(HeroSliderRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        int count = model.Slides.Count;
        if (count == 0)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(model.CssClasses)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(E(model.AnchorId)).Append('"');
        }

        sb.Append(" data-umbfy-component=\"hero-slider\" data-umbfy-variant=\"").Append(E(model.VariantId)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.ThemeScopeAttribute))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(model.ThemeScopeAttribute)).Append('"');
        }

        // One slide is just a hero: no carousel semantics, no controls, no script.
        bool carousel = count > 1;
        if (carousel)
        {
            sb.Append(" data-umbfy-hero-slider data-autoplay=\"")
                .Append((model.AutoplaySeconds * 1000).ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Append("\" role=\"region\" aria-roledescription=\"carousel\" aria-label=\"")
                .Append(string.IsNullOrWhiteSpace(model.Label) ? VisitorTexts.Html(FormTexts.HeroSlider) : E(model.Label)).Append('"');
        }

        sb.Append("><div class=\"umbfy-hero-slider__track\">");
        for (int i = 0; i < count; i++)
        {
            sb.Append("<div class=\"umbfy-hero-slider__slide\"");
            if (carousel)
            {
                sb.Append(" role=\"group\" aria-roledescription=\"slide\" aria-label=\"")
                    .Append(VisitorTexts.Html(FormTexts.SlideOf, i + 1, count)).Append('"');
            }

            sb.Append(i == 0 ? " data-active>" : ">").Append(model.Slides[i]).Append("</div>");
        }

        sb.Append("</div>");
        if (carousel)
        {
            AppendHeroSliderControls(sb, model, count);
        }

        return sb.Append("</section>").ToString();
    }

    private static void AppendHeroSliderControls(StringBuilder sb, HeroSliderRenderModel model, int count)
    {
        bool arrows = model.Controls != "dots";
        // Thumbnails take the place of the dots, so they always show: they are what the style is for.
        bool thumbnails = HeroSliderLayout.HasThumbnails(model.VariantId);
        bool dots = model.Controls != "arrows" && !thumbnails;
        sb.Append("<div class=\"umbfy-hero-slider__controls\" hidden>");
        if (thumbnails)
        {
            AppendHeroSliderThumbnails(sb, model.Previews, count);
            if (!arrows && model.AutoplaySeconds == 0)
            {
                sb.Append("</div>");
                return;
            }
        }

        sb.Append("<div class=\"umbfy-hero-slider__bar\" role=\"group\" aria-label=\"")
            .Append(VisitorTexts.Html(FormTexts.SlideControls)).Append("\">");
        if (model.AutoplaySeconds > 0)
        {
            // WCAG 2.2.2: anything that moves by itself can be stopped, whatever controls the editor chose.
            sb.Append("<button type=\"button\" class=\"umbfy-hero-slider__pause\" data-umbfy-slider-pause aria-label=\"")
                .Append(VisitorTexts.Html(FormTexts.PauseSlides)).Append("\" data-label-pause=\"")
                .Append(VisitorTexts.Html(FormTexts.PauseSlides)).Append("\" data-label-play=\"")
                .Append(VisitorTexts.Html(FormTexts.PlaySlides)).Append("\"></button>");
        }

        if (arrows)
        {
            sb.Append("<button type=\"button\" class=\"umbfy-hero-slider__arrow umbfy-hero-slider__arrow--prev\" data-umbfy-slider-prev aria-label=\"")
                .Append(VisitorTexts.Html(FormTexts.PreviousSlide)).Append("\"></button>");
        }

        if (dots)
        {
            for (int i = 0; i < count; i++)
            {
                sb.Append("<button type=\"button\" class=\"umbfy-hero-slider__dot\" data-umbfy-slider-dot aria-label=\"")
                    .Append(VisitorTexts.Html(FormTexts.GoToSlide, i + 1)).Append("\" aria-current=\"").Append(i == 0 ? "true" : "false").Append("\"></button>");
            }
        }

        if (arrows)
        {
            sb.Append("<button type=\"button\" class=\"umbfy-hero-slider__arrow umbfy-hero-slider__arrow--next\" data-umbfy-slider-next aria-label=\"")
                .Append(VisitorTexts.Html(FormTexts.NextSlide)).Append("\"></button>");
        }

        sb.Append("</div></div>");
    }

    private static void AppendHeroSliderThumbnails(StringBuilder sb, IReadOnlyList<HeroSliderPreview>? previews, int count)
    {
        sb.Append("<div class=\"umbfy-hero-slider__thumbs\" role=\"group\" aria-label=\"")
            .Append(VisitorTexts.Html(FormTexts.SlideControls)).Append("\">");
        for (int i = 0; i < count; i++)
        {
            HeroSliderPreview? preview = previews?.ElementAtOrDefault(i);
            string name = VisitorTexts.Html(FormTexts.GoToSlide, i + 1);
            sb.Append("<button type=\"button\" class=\"umbfy-hero-slider__thumb\" data-umbfy-slider-dot aria-label=\"").Append(name);
            if (!string.IsNullOrWhiteSpace(preview?.Title))
            {
                sb.Append(": ").Append(E(preview.Title));
            }

            sb.Append("\" aria-current=\"").Append(i == 0 ? "true" : "false")
                .Append("\"><span class=\"umbfy-hero-slider__thumb-image\">");
            if (preview?.ImageUrl is { } image)
            {
                sb.Append("<img src=\"").Append(E(image)).Append("\" alt=\"\"").Append(ResponsiveImages.Attributes(image, "12rem"))
                    .Append(" loading=\"lazy\" decoding=\"async\" width=\"320\" height=\"180\" />");
            }
            else
            {
                sb.Append(i + 1);
            }

            sb.Append("</span>");
            if (!string.IsNullOrWhiteSpace(preview?.Title))
            {
                sb.Append("<span class=\"umbfy-hero-slider__thumb-title\">").Append(E(preview.Title)).Append("</span>");
            }

            sb.Append("</button>");
        }

        sb.Append("</div>");
    }

    private static void AppendHeroSupport(StringBuilder sb, HeroContent content)
    {
        if (!string.IsNullOrWhiteSpace(content.SupportingText))
        {
            sb.Append("<p class=\"umbfy-hero__support\">").Append(E(content.SupportingText)).Append("</p>");
        }
    }

    /// <summary>
    /// Card / Elevated / Inverted (or any <c>umbfy-cd--panel</c>) without full-width: media and colour
    /// belong on the floating panel. Full-width keeps the full-section band.
    /// </summary>
    internal static bool HeroUsesPanelSurface(string? cssClasses)
    {
        if (string.IsNullOrWhiteSpace(cssClasses))
        {
            return false;
        }

        bool panel = cssClasses.Contains("umbfy-cd--panel", StringComparison.Ordinal);
        bool fullWidth = cssClasses.Contains("umbfy-width-full", StringComparison.Ordinal);
        return panel && !fullWidth;
    }

    /// <summary>
    /// The hero's own photo or video fills the band, so a Background colour, scheme or gradient (or a picked Section
    /// style) had nothing left to paint: every one of them looked the same. It becomes the layer over the media
    /// instead: a dark one keeps the light text, a light one brings its own dark text (<c>umbfy-light-media</c>, as
    /// on a Background photo). An overlay colour picked in Background wins.
    /// </summary>
    internal static (string Classes, string Style) TintHeroMedia(string cssClasses, string style)
    {
        List<string> parts = [.. style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

        // Transparent means no colour behind the hero, not "without its photo": the shorthand removed the photo too and
        // left light text on a grey layer.
        parts.Remove("background:transparent");

        // A gradient and the hero's own photo are both a background-image, so the gradient replaced the photo.
        const string Image = "background-image:";
        int at = parts.FindIndex(p => p.StartsWith(Image, StringComparison.Ordinal) && p.Contains("-gradient(", StringComparison.Ordinal));
        string? paint = at < 0 ? null : parts[at][Image.Length..];
        if (at >= 0)
        {
            parts.RemoveAt(at);
        }

        HashSet<string> classes = new(cssClasses.Split(' ', StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
        bool coloured = (classes.Contains("umbfy-has-bg") || classes.Contains("umbfy-section-colours")) && !classes.Contains("umbfy-has-bg-image");
        if (!coloured || parts.Exists(p => p.StartsWith("--umbfy-overlay-color:", StringComparison.Ordinal)))
        {
            return (string.Empty, Join(parts));
        }

        bool dark = classes.Contains("umbfy-on-dark");
        const string Colour = "background-color:";
        if (paint is null && parts.Find(p => p.StartsWith(Colour, StringComparison.Ordinal)) is { } colour)
        {
            paint = colour[Colour.Length..];
        }

        if (paint is not null)
        {
            parts.Insert(0, "--umbfy-hero-tint:" + paint);
            if (!dark && !classes.Contains("umbfy-scheme"))
            {
                // A plain colour has no scheme to take its dark text from.
                parts.Add("--umbfy-s-fg:var(--umbfy-scheme-light-fg, #0f172a)");
            }
        }

        return (dark ? " umbfy-hero--tint" : " umbfy-hero--tint umbfy-light-media", Join(parts));

        static string Join(List<string> values) => string.Concat(values.Select(p => p + ";"));
    }

    /// <summary>
    /// Moves band paint (background / overlay / text colour vars) onto the panel for panel-surface heroes.
    /// Leaves no paint on the section so the page background shows around the card; only what is read there stays:
    /// the background video's address (umbfy-bg-video.js) and the text colour the section's colour tokens use.
    /// </summary>
    internal static (string SectionStyle, string PanelStyle) SplitHeroSurfaceStyles(string style)
    {
        if (string.IsNullOrWhiteSpace(style))
        {
            return (string.Empty, string.Empty);
        }

        StringBuilder section = new();
        StringBuilder panel = new();
        foreach (string raw in style.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int colon = raw.IndexOf(':');
            if (colon <= 0)
            {
                continue;
            }

            string property = raw[..colon].Trim();
            StringBuilder? target = IsHeroPanelSurfaceProperty(property) ? panel
                : property is "--umbfy-bg-video" or "--umbfy-band-fg" or "--umbfy-s-bg" or "--umbfy-s-fg" or "--umbfy-hero-tint" ? section
                : null;
            target?.Append(property).Append(':').Append(raw[(colon + 1)..].Trim()).Append(';');
        }

        return (section.ToString(), panel.ToString());
    }

    private static bool IsHeroPanelSurfaceProperty(string property) =>
        property.Equals("background", StringComparison.OrdinalIgnoreCase)
        || property.Equals("background-color", StringComparison.OrdinalIgnoreCase)
        || property.Equals("background-image", StringComparison.OrdinalIgnoreCase)
        || property.Equals("background-size", StringComparison.OrdinalIgnoreCase)
        || property.Equals("background-position", StringComparison.OrdinalIgnoreCase)
        || property.Equals("background-repeat", StringComparison.OrdinalIgnoreCase)
        || property.Equals("color", StringComparison.OrdinalIgnoreCase)
        || property.StartsWith("--umbfy-overlay-", StringComparison.OrdinalIgnoreCase)
        || property.Equals("--umbfy-bg-image-sm", StringComparison.OrdinalIgnoreCase)
        || property.Equals("--umbfy-color-text-primary", StringComparison.OrdinalIgnoreCase)
        || property.Equals("--umbfy-color-text-secondary", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Full-bleed muted autoplay background for Hero overlay variants (file, YouTube, or Vimeo) plus unmute control.
    /// </summary>
    private static void AppendHeroBackgroundVideo(StringBuilder sb, HeroContent content)
    {
        sb.Append("<div class=\"umbfy-hero__video umbfy-parallax-target\">");
        string title = content.MediaAlt ?? VisitorTexts.Current[FormTexts.BackgroundVideo];
        if (content.HasEmbed && HeroBackgroundEmbedUrl(content.EmbedUrl) is { } embed)
        {
            AppendHeroEmbedPlayer(sb, embed, title, background: true, SafeCssUrl(content.MediaUrl), content.EmbedWaitsForConsent);
        }
        else if (SafeCssUrl(content.VideoUrl) is { } videoSrc)
        {
            sb.Append("<video autoplay muted loop playsinline preload=\"metadata\"");
            if (!string.IsNullOrWhiteSpace(content.MediaUrl) && SafeCssUrl(content.MediaUrl) is { } poster)
            {
                sb.Append(" poster=\"").Append(E(poster)).Append('"');
            }

            sb.Append("><source src=\"").Append(E(videoSrc)).Append("\" type=\"")
                .Append(videoSrc.EndsWith(".webm", StringComparison.OrdinalIgnoreCase) ? "video/webm" : "video/mp4")
                .Append("\"></video>");
        }
        else if (SafeCssUrl(content.MediaUrl) is { } fallbackPoster)
        {
            // Poster-only fallback when the file URL/embed failed validation.
            sb.Append("<img src=\"").Append(E(fallbackPoster)).Append("\" alt=\"\" aria-hidden=\"true\" />");
        }

        sb.Append("</div>");
        AppendHeroVideoControls(sb);
    }

    /// <summary>
    /// A YouTube / Vimeo player. The poster (when there is one) sits underneath: the hero video script reveals the
    /// player only while it is actually playing, so visitors never see the provider's play button, title or end
    /// screen. Without JavaScript the player shows as before.
    /// With <paramref name="waitsForConsent"/> the address is only offered to that script, which loads the player after
    /// "Marketing" consent or when the visitor presses play; until then nothing is requested from the provider.
    /// </summary>
    private static void AppendHeroEmbedPlayer(StringBuilder sb, string embedUrl, string title, bool background, string? poster, bool waitsForConsent)
    {
        if (!background)
        {
            sb.Append("<div class=\"umbfy-hero__embed\">");
        }

        if (poster is not null)
        {
            sb.Append("<img class=\"umbfy-hero__poster\" src=\"").Append(E(poster)).Append("\" alt=\"\" aria-hidden=\"true\" />");
        }

        sb.Append("<iframe data-umbfy-hero-player");
        sb.Append(waitsForConsent ? " data-umbfy-consent-src=\"" : " src=\"").Append(E(embedUrl)).Append("\" title=\"").Append(E(title))
            .Append("\" loading=\"eager\" referrerpolicy=\"strict-origin-when-cross-origin\"")
            .Append(" allow=\"accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture\"")
            .Append(" allowfullscreen sandbox=\"allow-scripts allow-same-origin allow-presentation\"");
        if (background)
        {
            sb.Append(" tabindex=\"-1\" aria-hidden=\"true\"");
        }

        sb.Append("></iframe>");
        if (!background)
        {
            sb.Append("</div>");
        }
    }

    /// <summary>Pause / play (WCAG 2.2.2: moving content that starts by itself can be stopped) and unmute.</summary>
    private static void AppendHeroVideoControls(StringBuilder sb)
    {
        sb.Append("<button type=\"button\" class=\"umbfy-hero__pause\" data-umbfy-hero-pause")
            .Append(" aria-pressed=\"false\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.PauseVideo)).Append("\" title=\"").Append(VisitorTexts.Html(FormTexts.PauseVideo)).Append("\">")
            .Append("<span class=\"umbfy-visually-hidden\" data-umbfy-hero-pause-label>").Append(VisitorTexts.Html(FormTexts.Pause)).Append("</span>")
            .Append("</button>");
        AppendHeroSoundToggle(sb);
    }

    private static void AppendHeroSoundToggle(StringBuilder sb) =>
        sb.Append("<button type=\"button\" class=\"umbfy-hero__sound\" data-umbfy-hero-sound")
            .Append(" aria-pressed=\"false\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.UnmuteVideo)).Append("\" title=\"").Append(VisitorTexts.Html(FormTexts.UnmuteVideo)).Append("\">")
            .Append("<span class=\"umbfy-visually-hidden\" data-umbfy-hero-sound-label>").Append(VisitorTexts.Html(FormTexts.Unmute)).Append("</span>")
            .Append("</button>");

    /// <summary>
    /// Builds a muted autoplay/loop embed URL for YouTube or Vimeo background (and inline autoplay) heroes.
    /// Enables the JS API so the unmute control can turn sound on after a visitor gesture.
    /// </summary>
    private static string? QueryValue(Uri uri, string key)
    {
        foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] pair = part.Split('=', 2);
            if (pair.Length == 2 && pair[0] == key)
            {
                return Uri.UnescapeDataString(pair[1]);
            }
        }

        return null;
    }

    internal static string? HeroBackgroundEmbedUrl(string? embedUrl)
    {
        if (SafeCssUrl(embedUrl) is not { } safe ||
            !Uri.TryCreate(safe, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        string host = uri.Host.ToLowerInvariant();
        if (host is "www.youtube-nocookie.com" or "www.youtube.com" or "youtube.com" or "youtube-nocookie.com")
        {
            string id = uri.AbsolutePath.Trim('/').Split('/').LastOrDefault() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(id) ||
                id.Length > 32 ||
                id.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_')))
            {
                return null;
            }

            // Base path only — drop any prior query so we control autoplay/mute/loop params. The start time stays
            // (the hero video script also returns there when the video loops).
            int? start = Marketing.VideoEmbedValidator.StartSeconds(QueryValue(uri, "start"));
            return "https://www.youtube-nocookie.com/embed/" + id
                + "?rel=0&autoplay=1&mute=1&controls=0&playsinline=1&loop=1&playlist=" + id
                + "&modestbranding=1&iv_load_policy=3&disablekb=1&fs=0&enablejsapi=1"
                + (start is { } s ? "&start=" + s.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
        }

        if (host is "player.vimeo.com" or "vimeo.com" or "www.vimeo.com")
        {
            string id = uri.AbsolutePath.Trim('/').Split('/').LastOrDefault() ?? string.Empty;
            if (!System.Text.RegularExpressions.Regex.IsMatch(id, @"^\d{6,12}$"))
            {
                return null;
            }

            int? vimeoStart = Marketing.VideoEmbedValidator.StartSeconds(uri.Fragment.StartsWith("#t=", StringComparison.Ordinal) ? uri.Fragment[3..] : null);
            return "https://player.vimeo.com/video/" + id
                + "?autoplay=1&muted=1&background=1&loop=1&api=1"
                + (vimeoStart is { } vs ? "#t=" + vs.ToString(System.Globalization.CultureInfo.InvariantCulture) + "s" : string.Empty);
        }

        return null;
    }

    public string RenderNavigation(ResolvedNavigation nav, string? id = null) => NavigationMarkup(nav, id, VisitorTexts.Current[FormTexts.PrimaryNavigation]);

    /// <inheritdoc />
    public string RenderNavigation(ResolvedNavigation nav, string? id, string label, string extraClasses) => NavigationMarkup(nav, id, label, extraClasses);

    private static string NavigationMarkup(ResolvedNavigation nav, string? id, string label, string extraClasses = "")
    {
        ArgumentNullException.ThrowIfNull(nav);
        StringBuilder sb = new();
        sb.Append("<nav");
        if (!string.IsNullOrWhiteSpace(id))
        {
            sb.Append(" id=\"").Append(E(id)).Append('"');
        }

        sb.Append(" class=\"umbfy-nav umbfy-nav--").Append(E(nav.DisplayVariant)).Append(E(extraClasses))
            .Append("\" aria-label=\"").Append(E(label)).Append("\">");
        sb.Append("<ul class=\"umbfy-nav__list\">");
        int counter = 0;
        foreach (ResolvedNavigationItem item in nav.Items.Where(i => i.CanRender))
        {
            AppendNavItem(sb, item, id ?? "umbfy-nav", ref counter, topLevel: true);
        }

        sb.Append("</ul></nav>");
        return sb.ToString();
    }

    /// <summary>
    /// The site's Logo for Dark Backgrounds is shown in footers with a dark or brand background, unless the
    /// Footer Design asks for the logo in its own colours or white.
    /// </summary>
    private static bool UsesAlternateFooterLogo(SiteBuilder.Footers.FooterDesign? design) =>
        design?.Logo is null && design?.Background is not ("light" or "subtle");

    // darkModeLogo (the header): also render the site's Logo for Dark Backgrounds, which CSS shows instead of the
    // logo while the theme's dark mode is on; only one of the two is ever displayed, so a screen reader reads one.
    public string RenderBranding(BrandIdentity brand, bool preferAlternate = false, bool darkModeLogo = false)
    {
        ArgumentNullException.ThrowIfNull(brand);
        bool alternate = preferAlternate && !string.IsNullOrWhiteSpace(brand.AlternateLogoUrl);
        string? logo = alternate ? brand.AlternateLogoUrl : brand.LogoUrl;
        bool hasLogo = !string.IsNullOrWhiteSpace(logo);
        bool darkLogo = darkModeLogo && !alternate && hasLogo && !string.IsNullOrWhiteSpace(brand.AlternateLogoUrl)
                        && !string.Equals(brand.AlternateLogoUrl, logo, StringComparison.Ordinal);
        StringBuilder sb = new();
        sb.Append("<a class=\"umbfy-brand umbfy-brand--").Append(E(brand.LogoSize)).Append(darkLogo ? " umbfy-brand--has-dark-logo" : string.Empty)
            .Append("\" href=\"").Append(E(brand.HomeUrl ?? "/")).Append("\">");
        if (hasLogo)
        {
            sb.Append("<img class=\"umbfy-brand__logo").Append(alternate ? " umbfy-brand__logo--alt" : string.Empty).Append("\" src=\"").Append(E(logo))
                .Append("\" alt=\"").Append(E(brand.AltText ?? brand.TextFallback))
                .Append("\" width=\"160\" height=\"40\" loading=\"eager\" decoding=\"async\" />");
        }

        if (darkLogo)
        {
            sb.Append("<img class=\"umbfy-brand__logo umbfy-brand__logo--dark-mode\" src=\"").Append(E(brand.AlternateLogoUrl))
                .Append("\" alt=\"").Append(E(brand.AltText ?? brand.TextFallback))
                .Append("\" width=\"160\" height=\"40\" loading=\"lazy\" decoding=\"async\" />");
        }

        // Site name when there is no logo, or beside the logo when the theme asks for it.
        if ((!hasLogo || brand.ShowNameWithLogo) && !string.IsNullOrWhiteSpace(brand.TextFallback))
        {
            sb.Append("<span class=\"umbfy-brand__text\">").Append(E(brand.TextFallback)).Append("</span>");
        }

        sb.Append("</a>");
        return sb.ToString();
    }

    public string RenderButtonGroup(UmbfyButtonGroupRenderModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        StringBuilder sb = new();
        string align = E(model.Appearance.Alignment);
        string gap = E(model.Appearance.Gap);
        string wrap = model.Appearance.Wrap ? "umbfy-btn-group--wrap" : "umbfy-btn-group--nowrap";
        string stack = model.Appearance.StackOnMobile ? " umbfy-btn-group--stack-mobile" : string.Empty;
        sb.Append("<div class=\"").Append(E(model.CssClasses))
            .Append(" umbfy-btn-group umbfy-btn-group--align-").Append(align)
            .Append(" umbfy-btn-group--gap-").Append(gap).Append(' ').Append(wrap).Append(stack)
            .Append("\" role=\"group\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.Actions)).Append("\">");
        foreach (UmbfyButton button in model.Group.Buttons.Where(b => b.CanRender))
        {
            var link = button.Link;
            sb.Append("<a class=\"umbfy-btn ").Append(E(button.CssModifier))
                .Append(" umbfy-btn--").Append(E(button.Size)).Append("\" href=\"")
                .Append(E(link.Href)).Append('"');
            AppendTargetRel(sb, link);
            if (!string.IsNullOrEmpty(link.AriaLabel))
            {
                sb.Append(" aria-label=\"").Append(E(link.AriaLabel)).Append('"');
            }

            // Read by umbfy-consent.js, which sends the click to the site's analytics once consented.
            if (button.Tracking.Enabled)
            {
                if (!string.IsNullOrWhiteSpace(button.Tracking.InteractionId))
                {
                    sb.Append(" data-umbfy-track=\"").Append(E(button.Tracking.InteractionId)).Append('"');
                }

                if (!string.IsNullOrWhiteSpace(button.Tracking.EventName))
                {
                    sb.Append(" data-umbfy-event=\"").Append(E(button.Tracking.EventName)).Append('"');
                }
            }

            sb.Append('>');
            if (button.Icon is not null && button.IconPosition == "start")
            {
                sb.Append("<span class=\"umbfy-btn__icon\" aria-hidden=\"true\" data-icon=\"")
                    .Append(E(button.Icon)).Append("\"></span>");
            }

            sb.Append(E(link.Label));
            if (button.Icon is not null && button.IconPosition == "end")
            {
                sb.Append("<span class=\"umbfy-btn__icon\" aria-hidden=\"true\" data-icon=\"")
                    .Append(E(button.Icon)).Append("\"></span>");
            }

            sb.Append("</a>");
        }

        sb.Append("</div>");
        return sb.ToString();
    }

    public string RenderSocialLinks(IReadOnlyList<ResolvedSocialLink> links)
    {
        StringBuilder sb = new();
        sb.Append("<ul class=\"umbfy-social\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.SocialLinks)).Append("\">");
        foreach (ResolvedSocialLink item in links.Where(l => l.CanRender))
        {
            sb.Append("<li><a class=\"umbfy-social__link umbfy-social__link--")
                .Append(E(item.PlatformId)).Append("\" href=\"").Append(E(item.Link.Href)).Append('"');
            AppendTargetRel(sb, item.Link);
            sb.Append(" aria-label=\"").Append(E(item.AccessibleLabel)).Append("\">")
                .Append(E(item.AccessibleLabel)).Append("</a></li>");
        }

        sb.Append("</ul>");
        return sb.ToString();
    }

    public string RenderBreadcrumbs(BreadcrumbTrail trail)
    {
        if (trail.Items.Count == 0)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        sb.Append("<nav class=\"umbfy-breadcrumbs\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.Breadcrumb)).Append("\"><ol>");
        foreach (BreadcrumbItem item in trail.Items)
        {
            sb.Append("<li>");
            if (item.IsCurrent || string.IsNullOrWhiteSpace(item.Href))
            {
                sb.Append("<span aria-current=\"page\">").Append(E(item.Label)).Append("</span>");
            }
            else
            {
                sb.Append("<a href=\"").Append(E(item.Href)).Append("\">").Append(E(item.Label)).Append("</a>");
            }

            sb.Append("</li>");
        }

        sb.Append("</ol></nav>");
        if (trail.IncludeStructuredData)
        {
            var jsonLd = new
            {
                context = "https://schema.org",
                type = "BreadcrumbList",
                itemListElement = trail.Items.Select((item, index) => new
                {
                    type = "ListItem",
                    position = index + 1,
                    name = item.Label,
                    item = item.Href,
                }).ToArray(),
            };
            string json = JsonSerializer.Serialize(jsonLd)
                .Replace("\"context\"", "\"@context\"", StringComparison.Ordinal)
                .Replace("\"type\"", "\"@type\"", StringComparison.Ordinal);
            sb.Append("<script type=\"application/ld+json\">").Append(json).Append("</script>");
        }

        return sb.ToString();
    }

    public string RenderMobileNavScriptTag() =>
        "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-mobile-nav.js") + "\"></script>";

    /// <summary>
    /// A menu entry. Entries with a dropdown get a disclosure button (aria-expanded) so the dropdown works
    /// with keyboards and touch screens, not only on hover; an entry without its own link is the button.
    /// </summary>
    private static void AppendNavItem(StringBuilder sb, ResolvedNavigationItem item, string idPrefix, ref int counter, bool topLevel)
    {
        ResolvedNavigationItem[] children = item.Children.Where(c => c.CanRender).ToArray();
        string active = item.IsActive ? " umbfy-nav__item--active" : string.Empty;
        string ancestor = item.IsAncestorActive ? " umbfy-nav__item--ancestor" : string.Empty;
        string parent = children.Length > 0 ? " umbfy-nav__item--has-children" : string.Empty;
        string mega = item.Mega && topLevel && children.Length > 0 ? " umbfy-nav__item--mega" : string.Empty;
        string split = item.SplitStart && topLevel ? " umbfy-nav__item--split" : string.Empty;
        string panel = mega.Length > 0 ? MegaClasses(item.MegaPanel, children) : string.Empty;
        sb.Append("<li class=\"umbfy-nav__item").Append(active).Append(ancestor).Append(parent).Append(mega).Append(panel).Append(split).Append("\">");

        string? submenuId = children.Length > 0 ? idPrefix + "-sub-" + (++counter).ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        if (item.HasLink)
        {
            sb.Append("<a class=\"umbfy-nav__link\" href=\"").Append(E(item.Link.Href)).Append('"');
            AppendTargetRel(sb, item.Link);
            if (item.IsActive)
            {
                sb.Append(" aria-current=\"page\"");
            }

            sb.Append('>');
            AppendNavLabel(sb, item, withDetails: !topLevel);
            sb.Append("</a>");
            if (submenuId is not null)
            {
                sb.Append("<button type=\"button\" class=\"umbfy-nav__toggle\" aria-expanded=\"false\" aria-controls=\"").Append(submenuId)
                    .Append("\" data-umbfy-submenu-toggle><span class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.Submenu, item.Label))
                    .Append("</span><span class=\"umbfy-nav__chevron\" aria-hidden=\"true\"></span></button>");
            }
        }
        else if (submenuId is not null)
        {
            sb.Append("<button type=\"button\" class=\"umbfy-nav__link umbfy-nav__toggle umbfy-nav__toggle--label\" aria-expanded=\"false\" aria-controls=\"")
                .Append(submenuId).Append("\" data-umbfy-submenu-toggle>").Append(E(item.Label))
                .Append("<span class=\"umbfy-nav__chevron\" aria-hidden=\"true\"></span></button>");
        }

        if (submenuId is not null)
        {
            sb.Append("<ul id=\"").Append(submenuId).Append("\" class=\"umbfy-nav__children\">");
            if (children.Any(c => c.Heading))
            {
                AppendGroups(sb, children, submenuId, idPrefix, ref counter);
            }
            else
            {
                foreach (ResolvedNavigationItem child in children)
                {
                    AppendNavItem(sb, child, idPrefix, ref counter, topLevel: false);
                }
            }

            if (mega.Length > 0 && item.MegaPanel?.Featured is { } featured)
            {
                AppendFeatured(sb, featured);
            }

            sb.Append("</ul>");
        }

        sb.Append("</li>");
    }

    /// <summary>Mega menu layout classes (SK-08.4.4); none for an entry without options (unchanged markup).</summary>
    private static string MegaClasses(ResolvedMegaPanel? panel, ResolvedNavigationItem[] children)
    {
        if (panel is null)
        {
            return string.Empty;
        }

        StringBuilder classes = new();
        if (panel.Columns is { } columns)
        {
            classes.Append(" umbfy-mega--cols-").Append(columns.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        if (panel.FullWidth)
        {
            classes.Append(" umbfy-mega--full");
        }

        if (panel.Featured is not null)
        {
            // The featured column spans every row of links (groups when headed, otherwise single links).
            int cells = children.Any(c => c.Heading) ? children.Count(c => c.Heading) + (children[0].Heading ? 0 : 1) : children.Length;
            int rows = Math.Clamp((int)Math.Ceiling(cells / (double)(panel.Columns ?? 3)), 1, 4);
            classes.Append(" umbfy-mega--featured");
            if (rows > 1)
            {
                classes.Append(" umbfy-mega--rows-").Append(rows.ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        return classes.ToString();
    }

    /// <summary>
    /// Category headings split a dropdown into labelled groups: each heading starts a group (a column
    /// in mega menus) whose links are a list named by the heading.
    /// </summary>
    private static void AppendGroups(StringBuilder sb, ResolvedNavigationItem[] children, string submenuId, string idPrefix, ref int counter)
    {
        List<(ResolvedNavigationItem? Heading, List<ResolvedNavigationItem> Links)> groups = [];
        foreach (ResolvedNavigationItem child in children)
        {
            if (child.Heading || groups.Count == 0)
            {
                groups.Add((child.Heading ? child : null, []));
            }

            if (!child.Heading)
            {
                groups[^1].Links.Add(child);
            }
        }

        int index = 0;
        foreach ((ResolvedNavigationItem? heading, List<ResolvedNavigationItem> links) in groups.Where(g => g.Links.Count > 0))
        {
            string headingId = submenuId + "-g" + (++index).ToString(System.Globalization.CultureInfo.InvariantCulture);
            sb.Append("<li class=\"umbfy-mega__group\">");
            if (heading is not null)
            {
                sb.Append("<span class=\"umbfy-mega__heading\" id=\"").Append(headingId).Append("\">").Append(E(heading.Label)).Append("</span>");
                sb.Append("<ul class=\"umbfy-mega__links\" aria-labelledby=\"").Append(headingId).Append("\">");
            }
            else
            {
                sb.Append("<ul class=\"umbfy-mega__links\">");
            }

            foreach (ResolvedNavigationItem link in links)
            {
                AppendNavItem(sb, link, idPrefix, ref counter, topLevel: false);
            }

            sb.Append("</ul></li>");
        }
    }

    /// <summary>
    /// The featured panel of a mega menu. Its image is only requested when the menu first opens
    /// (<c>data-umbfy-src</c>, swapped in by the navigation script); <c>noscript</c> keeps it without JavaScript.
    /// </summary>
    private static void AppendFeatured(StringBuilder sb, ResolvedMegaFeature featured)
    {
        sb.Append("<li class=\"umbfy-mega__featured\">");
        if (featured.Image is { } image)
        {
            string size = image.Width is int w && image.Height is int h
                ? " width=\"" + w.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\" height=\"" + h.ToString(System.Globalization.CultureInfo.InvariantCulture) + "\""
                : string.Empty;
            string? srcset = ResponsiveImages.SrcSet(image.Url, 1024);
            sb.Append("<img class=\"umbfy-mega__image\" alt=\"").Append(E(image.Alt)).Append('"').Append(size)
                .Append(" decoding=\"async\" data-umbfy-src=\"").Append(E(image.Url)).Append('"');
            if (srcset is not null)
            {
                sb.Append(" data-umbfy-srcset=\"").Append(E(srcset)).Append("\" sizes=\"(min-width: 64rem) 22rem, 100vw\"");
            }

            sb.Append("><noscript><img class=\"umbfy-mega__image\" src=\"").Append(E(image.Url)).Append("\" alt=\"").Append(E(image.Alt)).Append('"').Append(size).Append("></noscript>");
        }

        if (featured.Title is { } title)
        {
            sb.Append("<span class=\"umbfy-mega__title\">").Append(E(title)).Append("</span>");
        }

        if (featured.Text is { } text)
        {
            sb.Append("<span class=\"umbfy-mega__text\">").Append(E(text)).Append("</span>");
        }

        if (featured.Link is { } link)
        {
            sb.Append("<a class=\"umbfy-btn umbfy-btn--primary umbfy-btn--small umbfy-mega__cta\" href=\"").Append(E(link.Href)).Append('"');
            AppendTargetRel(sb, link);
            sb.Append('>').Append(E(string.IsNullOrWhiteSpace(link.Label) ? "Learn more" : link.Label)).Append("</a>");
        }

        sb.Append("</li>");
    }

    private static void AppendNavLabel(StringBuilder sb, ResolvedNavigationItem item, bool withDetails)
    {
        if (!withDetails || (item.Icon is null && item.Description is null))
        {
            sb.Append(E(item.Label));
            return;
        }

        if (item.Icon is { } icon)
        {
            sb.Append("<span class=\"umbfy-nav__icon\" data-icon=\"").Append(E(icon)).Append("\" aria-hidden=\"true\"></span>");
        }

        sb.Append("<span class=\"umbfy-nav__text\"><span class=\"umbfy-nav__title\">").Append(E(item.Label)).Append("</span>");
        if (item.Description is { } description)
        {
            sb.Append("<span class=\"umbfy-nav__description\">").Append(E(description)).Append("</span>");
        }

        sb.Append("</span>");
    }

    private static void AppendTargetRel(StringBuilder sb, Links.UmbfyLink link)
    {
        if (!string.IsNullOrEmpty(link.Target))
        {
            sb.Append(" target=\"").Append(E(link.Target)).Append('"');
        }

        if (!string.IsNullOrEmpty(link.Rel))
        {
            sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
        }
    }

    /// <summary>Click-to-play poster document for Hero YouTube/Vimeo iframes (same idea as marketing video).</summary>
    private static string HeroEmbedPosterDocument(string embedUrl, string posterUrl, string title)
    {
        string separator = embedUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return "<style>*{margin:0;padding:0}html,body{height:100%;overflow:hidden;background:#000}"
            + "a,img{position:absolute;inset:0;width:100%;height:100%}img{object-fit:cover}"
            + "a{display:flex;align-items:center;justify-content:center}"
            + "span{width:72px;height:72px;border-radius:50%;background:rgba(0,0,0,.65);color:#fff;font:32px/72px sans-serif;text-align:center}"
            + "a:focus-visible span,a:hover span{background:#000}</style>"
            + "<a href=\"" + E(embedUrl + separator + "autoplay=1") + "\" aria-label=\"" + VisitorTexts.Html(FormTexts.PlayVideoTitle, title) + "\">"
            + "<img src=\"" + E(posterUrl) + "\" alt=\"\"><span aria-hidden=\"true\">&#9654;</span></a>";
    }

    /// <summary>Only same-origin paths or http(s) URLs without characters that could break out of url('').</summary>
    internal static string? SafeCssUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        string trimmed = url.Trim();
        if (trimmed.IndexOfAny(['\'', '"', '(', ')', '\\', '<', '>', ';', '\n', '\r']) >= 0)
        {
            return null;
        }

        if (trimmed.StartsWith('/') && !trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            return trimmed;
        }

        return Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) && uri.Scheme is "https" or "http"
            ? uri.AbsoluteUri
            : null;
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
