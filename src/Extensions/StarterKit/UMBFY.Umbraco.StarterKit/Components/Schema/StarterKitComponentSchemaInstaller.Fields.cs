using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-08.12.6 component field review: free-text fields that only accept a few values become Choices (stored as text,
/// so existing values are untouched and stay editable), numbers get the bounds the renderer already enforces, and
/// fields whose meaning was unclear get names and help text. Aliases never change.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    public const string ChoiceUiAlias = PropertyEditorCatalog.Choice;

    /// <summary>Video shapes the renderer accepts ("w:h"); "Other…" keeps any w:h an editor typed before.</summary>
    internal const string VideoRatioItems = "16:9|Widescreen (16:9),4:3|Classic (4:3),1:1|Square (1:1),21:9|Cinema (21:9),9:16|Vertical (9:16)";

    /// <summary>Platforms with a known icon (SocialLinkModels.KnownPlatforms).</summary>
    internal const string SocialPlatformItems =
        "linkedin|LinkedIn,x|X (Twitter),facebook|Facebook,instagram|Instagram,youtube|YouTube,github|GitHub,mastodon|Mastodon,bluesky|Bluesky,custom|Other website";

    internal const string CurrencyItems = "USD|US dollar (USD),EUR|Euro (EUR),GBP|Pound sterling (GBP),INR|Indian rupee (INR),AUD|Australian dollar (AUD),CAD|Canadian dollar (CAD),CHF|Swiss franc (CHF),JPY|Japanese yen (JPY),SEK|Swedish krona (SEK),DKK|Danish krone (DKK),NOK|Norwegian krone (NOK),NZD|New Zealand dollar (NZD),SGD|Singapore dollar (SGD),AED|UAE dirham (AED),HKD|Hong Kong dollar (HKD),ZAR|South African rand (ZAR),BRL|Brazilian real (BRL),MXN|Mexican peso (MXN),PLN|Polish złoty (PLN),CZK|Czech koruna (CZK)";

    /// <summary>Names and help text per element (package-owned types only; aliases unchanged).</summary>
    internal static readonly IReadOnlyList<(Guid ElementKey, IReadOnlyDictionary<string, (string Name, string Description)> Labels)> ContentLabels =
    [
        (ComponentSchemaAliases.CountdownContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading (beside the timer in Banner and Side by Side)."),
            ("targetDate", "Target date", "Date, time and time zone the timer counts down to. Without one no timer shows."),
            ("units", "Units", CountdownUnitsHelp),
            ("whenEnded", "When It Ends", CountdownEndHelp),
            ("expiredMessage", "Expired message", "Shown instead of the timer once it reaches zero (the timer shows zeros without one)."),
            ("buttons", "Buttons", CountdownButtonsHelp))),
        (ComponentSchemaAliases.IconListContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading (beside the items in Side by Side)."),
            ("items", "Items", "Icon, title (optionally linked), badge and a short line each."),
            ("buttons", "Buttons", IconListButtonsHelp))),
        (ComponentSchemaAliases.ScheduleContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("items", "Sessions", "In order. Sessions with the same Day are grouped under it (or on its tab in Day Tabs)."),
            ("buttons", "Buttons", ScheduleButtonsHelp))),
        (ComponentSchemaAliases.ScheduleSessionKey, Labels(
            ("day", "Day", "Groups sessions, e.g. \"Day one\" or \"Friday 14 March\". Leave empty for a one-day event."),
            ("time", "Time", "As visitors should read it, e.g. \"9:30 – 10:30\"."),
            ("title", "Title", "Session name. Links to Link when set."),
            ("speaker", "Speaker", "Optional speaker name(s)."),
            ("speakerPhoto", "Speaker Photo", "Optional small round photo beside the speaker name."))),
        (ComponentSchemaAliases.SiteMapContentKey, Labels(
            ("startPage", "Start Page", SiteMapStartHelp),
            ("depth", "Levels", SiteMapDepthHelp),
            ("showDescriptions", "Show Page Descriptions", "Show each page's search description under its link."))),
        (ComponentSchemaAliases.CardGridContentKey, Labels(
            ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
            ("columns", "Columns", "Cards per row on desktops (1–6, default 3). Grid Layout in the settings sets each device and wins over this."),
            ("buttons", "Buttons", "Buttons under the heading and description."))),
        (ComponentSchemaAliases.FeatureGridContentKey, Labels(
            ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
            ("columns", "Columns", "Features per row on desktops (1–6, default 3). Grid Layout in the settings sets each device and wins over this."),
            ("description", "Description", "Short paragraph under the heading."),
            ("items", "Features", "Each feature can have its own Design settings (background, type styles, width)."),
            ("buttons", "Buttons", "Buttons under the heading and description."))),
        (ComponentSchemaAliases.TextSectionContentKey, Labels(
            ("heading", "Heading", "Title text and the HTML tag (h1–h6 or paragraph)."),
            ("body", "Body", "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
            ("buttons", "Buttons", "Buttons under the heading and body."))),
        (ComponentSchemaAliases.ContentMediaContentKey, Labels(
            ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
            ("media", "Image", "Beside, above, below or behind the text, depending on the style. Image Background uses it as a decorative backdrop."),
            ("mediaAlt", "Image Alt Text", "Describes the image for screen readers. Empty uses the media item's alt text."),
            ("body", "Body", "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
            ("buttons", "Buttons", "Buttons under the heading and body."))),
        (ComponentSchemaAliases.CtaBannerContentKey, Labels(
            ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
            ("media", "Image", "Below the copy (Centered), beside it (Split) or behind it under an overlay (Full Background). Horizontal and Compact are one-row strips and don't show it."),
            ("mediaAlt", "Image Alt Text", "Describes the image for screen readers. Empty uses the media item's alt text. A Full Background image is always treated as decoration."),
            ("buttons", "Buttons", "Buttons under the heading and description."))),
        (ComponentSchemaAliases.HeroContentKey, Labels(
            ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
            ("buttons", "Buttons", "Buttons under the heading and description."))),
        (ComponentSchemaAliases.FeatureItemKey, Labels(
            ("title", "Title", "Short name of the feature."),
            ("description", "Description", "One or two sentences under the title."),
            ("iconKey", "Icon", "Icon above the title (e.g. bolt, shield). Leave empty for text only."),
            ("link", "Link", "Optional link on the title."),
            ("badge", "Badge", "Small label, e.g. \"New\" or \"Popular\"."))),
        (ComponentSchemaAliases.CardItemKey, Labels(
            ("title", "Title", "Card heading."),
            ("description", "Description", "Supporting text under the title."),
            ("eyebrow", "Eyebrow", "Small line above the title."),
            ("badge", "Badge", "Small label on the card, e.g. \"Popular\"."),
            ("image", "Image", "Main image for Image Top / Side styles."),
            ("iconKey", "Icon", "Shown above the title (Icon cards)."),
            ("link", "Link", "Whole-card link when there are no buttons."),
            ("buttons", "Buttons", "Buttons at the bottom. With buttons, the title is not a link."))),
        (ComponentSchemaAliases.StatisticItemKey, Labels(
            ("value", "Number", "The figure, e.g. 98.5. Used when Display Text is empty."),
            ("prefix", "Before the Number", "e.g. \"$\" or \"+\"."),
            ("suffix", "After the Number", "e.g. \"%\" or \"k\"."),
            ("label", "Label", "What the number counts, e.g. \"Happy clients\"."),
            ("description", "Description", "Optional line below the label."),
            ("displayText", "Display Text", "Shown instead of the number when it is not a plain figure, e.g. \"24/7\"."),
            ("iconKey", "Icon", "Optional icon above the number (e.g. users, chart). Leave empty for a plain figure."))),
        (ComponentSchemaAliases.PricingContentKey, Labels(
            ("plans", "Plans", "Up to six plans. Each can have its own Design settings (background, type styles, width)."),
            ("monthlyLabel", "Monthly Label", "Switch option for the regular prices. Empty: \"Monthly\". The switch shows only when a plan has a Yearly Price."),
            ("yearlyLabel", "Yearly Label", "Switch option for the yearly prices. Empty: \"Yearly\"."),
            ("yearlyNote", "Yearly Note", "Optional highlight beside the yearly option, e.g. \"Save 20%\"."),
            ("startOnYearly", "Start on Yearly", "Show the yearly prices first."))),
        (ComponentSchemaAliases.PricingPlanKey, Labels(
            ("name", "Plan Name", "e.g. \"Starter\" or \"Team\"."),
            ("description", "Description", "Short pitch for who this plan suits."),
            ("price", "Price", "Numeric price. Ignored when Price Text is set."),
            ("currencyCode", "Currency", "Currency of the price (ISO code). Defaults to USD."),
            ("billingPeriod", "Billing Period", "e.g. \"per month\" or \"one-off\"."),
            ("displayPriceText", "Price Text", "Shown instead of the price, e.g. \"Free\" or \"Contact us\"."),
            ("highlighted", "Highlight This Plan", "Gives the plan the featured look."),
            ("badge", "Badge", "Small label, e.g. \"Popular\"."),
            ("features", "Features", "One feature per line. Start a line with \"-\" to show it as not included. Write \"Storage: 10 GB\" to show a value in the Comparison Table."),
            ("buttons", "Buttons", "Call-to-action buttons under the plan details."),
            ("yearlyPrice", "Yearly Price", "Optional: the price shown when visitors pick yearly billing. Setting it on any plan shows the Monthly / Yearly switch."),
            ("yearlyBillingPeriod", "Yearly Billing Period", "e.g. \"per month, billed yearly\". Empty uses the Billing Period."))),
        (ComponentSchemaAliases.TestimonialItemKey, Labels(
            ("quote", "Quote", "The words of the person. Use only quotes you have permission to publish."),
            ("authorName", "Author", "Name of the person quoted."),
            ("role", "Role", "Job title, e.g. \"Marketing Lead\"."),
            ("organization", "Organization", "Company or team name."),
            ("avatar", "Avatar", "Optional photo of the author."),
            ("logo", "Company Logo", "Optional organisation logo next to the author. Only use logos you have permission to show."),
            ("rating", "Rating", "Stars out of 5. Empty: no stars."))),
        (ComponentSchemaAliases.LogoItemKey, Labels(
            ("brandName", "Brand Name", "Name shown when there is no logo image, and used as fallback alt text."),
            ("logo", "Logo", "Brand mark, ideally SVG or a transparent PNG. Only use logos you have permission to show."),
            ("altText", "Alt Text", "Describe the logo for screen readers. Defaults to the brand name."),
            ("link", "Link", "Optional link when the visitor clicks the logo."))),
        (ComponentSchemaAliases.FaqItemKey, Labels(
            ("question", "Question", "The question visitors see."),
            ("answer", "Answer", "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
            ("initiallyOpen", "Open by Default", "Show this answer open when the page loads."),
            ("anchorId", "Anchor Id", "Lets you link straight to this question, e.g. \"refunds\" → page#refunds."),
            ("iconKey", "Icon", "Optional icon before the question."))),
        (ComponentSchemaAliases.FaqContentKey, Labels(
            ("introduction", "Introduction", "Short paragraph under the heading."),
            ("allowMultipleOpen", "Allow Several Open", "Off: opening one item closes the others."),
            ("buttons", "Buttons", "Under the items (beside them in Side by Side), e.g. \"Contact support\"."),
            ("faqStructuredData", "Mark Up as FAQ for Search Engines", "Adds FAQPage structured data with these questions and answers. Use it on one FAQ per page."))),
        (ComponentSchemaAliases.RelatedContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("content", "List Pages Below", "The pages under this page are listed (e.g. your News page). Hidden pages and the current page are left out."),
            ("maxItems", "Number of Pages", "How many pages to show (1–24, default 6)."),
            ("buttons", "Buttons", ListingButtonsHelp))),
        (ComponentSchemaAliases.TeamContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("columns", "Columns", "Members per row on desktops (1–6, default 3). Grid Layout in the settings sets each device and wins over this."),
            ("items", "Members", "Each member can have its own Design settings."),
            ("buttons", "Buttons", TeamButtonsHelp))),
        (ComponentSchemaAliases.TeamMemberKey, Labels(
            ("name", "Name", "Shown as the title; links to the member's page when Link is set."),
            ("role", "Role", "Job title, e.g. \"Head of Design\"."),
            ("bio", "Bio", "One or two sentences. Compact hides it."),
            ("photo", "Photo", "A portrait. Cropped to the photo shape set on the block."),
            ("photoAlt", "Photo Alt", "Optional. Leave empty when the photo only shows the person named beside it."),
            ("link", "Link", "Optional page about this person."),
            ("socialLinks", "Social Links", SocialLinksHelp))),
        (ComponentSchemaAliases.ProcessContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("items", "Steps", "In order. Each step can have its own Design settings."),
            ("buttons", "Buttons", ProcessButtonsHelp))),
        (ComponentSchemaAliases.StepItemKey, Labels(
            ("title", "Title", "Short, e.g. \"Book a call\"."),
            ("description", "Description", "One or two sentences."),
            ("stepLabel", "Step Label", "Optional, e.g. \"Week 1\". Replaces the number; with an icon it is shown above the title."),
            ("iconKey", "Icon", "Optional. Shown in the marker instead of the number."))),
        (ComponentSchemaAliases.CaseStudyContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("columns", "Columns", "Projects per row on desktops (1–6, default 3). Grid Layout in the settings sets each device and wins over this."),
            ("items", "Projects", "Each project can have its own Design settings."),
            ("buttons", "Buttons", CaseStudyButtonsHelp))),
        (ComponentSchemaAliases.CaseStudyItemKey, Labels(
            ("title", "Title", "Project name. Links to the case study when Link is set (the whole card is clickable)."),
            ("summary", "Summary", "One or two sentences. Compact hides it."),
            ("category", "Category", "Optional, e.g. \"Website\" or \"Branding\"."),
            ("client", "Client", "Optional client name."),
            ("image", "Image", "Landscape image of the work."),
            ("imageAlt", "Image Alt", "Describe what the image shows, or leave empty if it only illustrates the title."),
            ("link", "Link", "Optional page with the full case study."))),
        (ComponentSchemaAliases.VideoEmbedContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading (beside the video in Text Beside and Video First)."),
            ("sourceUrl", "Video", VideoSourceHelp),
            ("aspectRatio", "Shape", "Shape of the player. Default: widescreen 16:9."),
            ("poster", "Poster", "Image shown before play. Recommended: YouTube and Vimeo then load only when the visitor presses play, and a video file downloads nothing until then."),
            ("caption", "Caption", "Optional line under the player."),
            ("buttons", "Buttons", VideoButtonsHelp))),
        (ComponentSchemaAliases.LogoCloudContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("buttons", "Buttons", LogoCloudButtonsHelp))),
        (ComponentSchemaAliases.StatisticsContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("buttons", "Buttons", StatisticsButtonsHelp))),
        (ComponentSchemaAliases.TabsContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("defaultActiveIndex", "Open Tab", "Number of the tab that is open first (1 = first tab). A link to a tab's Anchor Id opens that tab instead."))),
        (ComponentSchemaAliases.TabItemKey, Labels(
            ("label", "Tab Label", "Short label on the tab button."),
            ("content", "Panel Content", "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed."),
            ("iconKey", "Icon", "Optional icon before the label."),
            ("media", "Image", "Optional image beside the content (under it on phones)."),
            ("mediaAlt", "Image Alt Text", "Describes the image for screen readers. Empty uses the media item's alt text."),
            ("buttons", "Buttons", "Buttons under the content."),
            ("anchorId", "Anchor Id", "A link to #this-id opens this tab, e.g. \"billing\" → yoursite.com/page#billing."))),
        (ComponentSchemaAliases.ImageGalleryContentKey, Labels(
            ("description", "Description", "Short paragraph under the heading."),
            ("items", "Images with Captions", "Images with their own alt text and caption, shown first."),
            ("images", "More Images", "Quick add: images without captions (alt text comes from the media item)."),
            ("enableLightbox", GalleryZoomName, GalleryZoomDescription),
            ("buttons", "Buttons", GalleryButtonsHelp))),
        (ComponentSchemaAliases.GalleryItemKey, Labels(
            ("image", "Image", "The photo or graphic."),
            ("altText", "Alt Text", "Describe the image for screen readers."),
            ("caption", "Caption", "Optional line under the image."))),
        (ComponentSchemaAliases.SocialLinkKey, Labels(
            ("platformId", "Platform", "Picks the icon. \"Other website\" shows a generic link icon."))),
    ];

    private async Task RefineComponentFieldsAsync(StarterKitDataTypeSet dts, List<string> created, List<string> skipped, CancellationToken cancellationToken)
    {
        IDataType videoRatio = await ChoiceAsync(SiteBuilderAliases.VideoRatioDataTypeKey, "UMBFY - Video Shape", SchemaFolderCatalog.DtMediaKey, VideoRatioItems, true, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType platform = await ChoiceAsync(SiteBuilderAliases.SocialPlatformDataTypeKey, "UMBFY - Social Platform", SchemaFolderCatalog.DtContentKey, SocialPlatformItems, false, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType currency = await ChoiceAsync(SiteBuilderAliases.CurrencyDataTypeKey, "UMBFY - Currency", SchemaFolderCatalog.DtContentKey, CurrencyItems, true, created, skipped, cancellationToken).ConfigureAwait(false);

        // 0.76: cards / features per row picked from drawings (still a whole number, so stored values are unchanged).
        IDataType columns = await BoundedIntegerAsync(SiteBuilderAliases.GridColumnsDataTypeKey, "UMBFY - Grid Columns", 1, 6, created, skipped, cancellationToken, PropertyEditorCatalog.ColumnsPicker).ConfigureAwait(false);
        IDataType rating = await BoundedIntegerAsync(SiteBuilderAliases.RatingDataTypeKey, "UMBFY - Rating", 1, 5, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType itemCount = await BoundedIntegerAsync(SiteBuilderAliases.ItemCountDataTypeKey, "UMBFY - Number of Items", 1, 24, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType pageSize = await BoundedIntegerAsync(SiteBuilderAliases.PageSizeDataTypeKey, "UMBFY - Results per Page", 1, 50, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType tabNumber = await BoundedIntegerAsync(SiteBuilderAliases.TabNumberDataTypeKey, "UMBFY - Tab Number", 1, 20, created, skipped, cancellationToken).ConfigureAwait(false);
        // 0.75: the countdown's moment is picked (date, time, time zone) instead of typed as ISO text. The upgrade
        // turns stored text into the picker's value; the renderer reads both.
        IDataType countdownDate = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.CountdownDateDataTypeKey,
                "UMBFY - Countdown Date",
                Marketing.CountdownDate.EditorAlias,
                Marketing.CountdownDate.EditorUiAlias,
                SchemaFolderCatalog.DtContentKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>
                {
                    ["timeFormat"] = "HH:mm",
                    ["timeZones"] = new Dictionary<string, object> { ["mode"] = "all", ["timeZones"] = Array.Empty<string>() },
                },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // Only properties still on the package's original data type move (a site's own choice is kept).
        Guid[] text = [dts.TextBox.Key];
        Guid[] integer = [dts.Integer.Key];
        (Guid Element, string Alias, IDataType Target, Guid[] From)[] repoints =
        [
            (ComponentSchemaAliases.VideoEmbedContentKey, "aspectRatio", videoRatio, text),
            (ComponentSchemaAliases.SocialLinkKey, "platformId", platform, text),
            (ComponentSchemaAliases.PricingPlanKey, "currencyCode", currency, text),
            (ComponentSchemaAliases.StatisticItemKey, "description", dts.Description, text),
            (ComponentSchemaAliases.CardGridContentKey, "columns", columns, integer),
            (ComponentSchemaAliases.FeatureGridContentKey, "columns", columns, integer),
            (ComponentSchemaAliases.TeamContentKey, "columns", columns, integer),
            (ComponentSchemaAliases.CaseStudyContentKey, "columns", columns, integer),
            (ComponentSchemaAliases.TestimonialItemKey, "rating", rating, integer),
            (ComponentSchemaAliases.RelatedContentKey, "maxItems", itemCount, integer),
            (SiteBuilderAliases.SearchResultsBlockKey, "pageSize", pageSize, integer),
            (ComponentSchemaAliases.TabsContentKey, "defaultActiveIndex", tabNumber, integer),
            (ComponentSchemaAliases.CountdownContentKey, Marketing.CountdownDate.PropertyAlias, countdownDate, text),
        ];
        foreach ((Guid element, string alias, IDataType target, Guid[] from) in repoints)
        {
            await RepointPropertyAsync(element, alias, target, from, created, cancellationToken).ConfigureAwait(false);
        }

        foreach ((Guid element, IReadOnlyDictionary<string, (string Name, string Description)> labels) in ContentLabels)
        {
            await EnsurePropertyLabelsAsync(element, labels, created, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// SK-08.15: Heading editor on every section heading, and Buttons on the Content tab under
    /// heading/description (same constant Content layout as Hero in SK-08.14). Upgrades repoint TextBox
    /// headings and move Buttons off the Items tab without changing aliases or stored values.
    /// Also ensures component <c>body</c> (and Hero description) use TipTap Rich Text, not TextArea.
    /// </summary>
    private async Task AdoptContentEditorsAsync(StarterKitDataTypeSet dts, List<string> created, CancellationToken cancellationToken)
    {
        // Body / rich supporting copy: TextArea or Description → TipTap Rich Text (alias unchanged).
        Guid[] fromPlainText = [dts.Description.Key, dts.TextArea.Key, dts.TextBox.Key];
        foreach ((Guid element, string alias, string name) in RichTextBodyProperties)
        {
            await RepointPropertyAsync(element, alias, dts.RichText, fromPlainText, created, cancellationToken)
                .ConfigureAwait(false);
            await EnsurePropertyLabelsAsync(
                    element,
                    Labels((alias, name,
                        "Formatted text (TipTap). Links, lists, headings and basic formatting are allowed.")),
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        Guid[] fromTextBox = [dts.TextBox.Key];
        foreach (Guid element in HeadingEditorElements)
        {
            await RepointPropertyAsync(element, "heading", dts.Heading, fromTextBox, created, cancellationToken).ConfigureAwait(false);
            // 0.77: the same help as ContentLabels (two texts made every upgrade rewrite them back and forth).
            await EnsurePropertyLabelsAsync(
                    element,
                    Labels(("heading", "Heading", EyebrowInHeadingElements.Contains(element)
                        ? "Title, HTML tag, optional eyebrow, weight and line."
                        : "Title text and the HTML tag (h1–h6 or paragraph).")),
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach ((Guid element, string[] contentOrder) in ContentTabLayouts)
        {
            // Move Content-tab eyebrow onto Advanced when Heading owns eyebrow chrome.
            bool retireEyebrow = EyebrowInHeadingElements.Contains(element);
            await ReconcileTabsAsync(
                    element,
                    [
                        ("content", "Content", contentOrder),
                        ..(retireEyebrow
                            ? new (string, string, string[])[] { ("advanced", "Advanced", ["eyebrow"]) }
                            : []),
                    ],
                    [],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
            if (retireEyebrow)
            {
                await EnsurePropertyLabelsAsync(
                        element,
                        Labels(("eyebrow", "Eyebrow (legacy)", "Prefer the eyebrow inside Heading. Kept for existing content.")),
                        created,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        // Sections that use Heading but are not in ContentTabLayouts (Team, Process, …).
        foreach (Guid element in EyebrowInHeadingElements)
        {
            if (ContentTabLayouts.Any(t => t.Element == element))
            {
                continue;
            }

            await ReconcileTabsAsync(
                    element,
                    [
                        ("content", "Content", ["heading"]),
                        ("advanced", "Advanced", ["eyebrow"]),
                    ],
                    [],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
            await EnsurePropertyLabelsAsync(
                    element,
                    Labels(
                        ("heading", "Heading", "Title, HTML tag, optional eyebrow, weight and line."),
                        ("eyebrow", "Eyebrow (legacy)", "Prefer the eyebrow inside Heading. Kept for existing content.")),
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // Drop empty Items tabs once Buttons moved to Content (list Items such as Features stay).
        foreach (Guid element in ButtonContentElements)
        {
            if (_contentTypes.Get(element) is not { } contentType)
            {
                continue;
            }

            PropertyGroup? items = contentType.PropertyGroups.FirstOrDefault(g =>
                string.Equals(g.Alias, "items", StringComparison.OrdinalIgnoreCase));
            if (items is null || (items.PropertyTypes?.Count ?? 0) > 0)
            {
                continue;
            }

            contentType.RemovePropertyGroup(items.Alias);
            Attempt<ContentTypeOperationStatus> update =
                await UpdateTypeAsync(contentType).ConfigureAwait(false);
            if (update.Success)
            {
                created.Add(contentType.Alias + ":items-tab-retired");
            }
        }
    }

    /// <summary>
    /// Component fields that should use TipTap Rich Text (Body and equivalent long copy).
    /// Upgrades repoint TextArea/Description/TextBox; schema definitions use <c>dts.RichText</c>.
    /// </summary>
    internal static readonly (Guid Element, string Alias, string Name)[] RichTextBodyProperties =
    [
        (ComponentSchemaAliases.TextSectionContentKey, "body", "Body"),
        (ComponentSchemaAliases.ContentMediaContentKey, "body", "Body"),
        (ComponentSchemaAliases.HeroContentKey, "description", "Description"),
        (ComponentSchemaAliases.FaqItemKey, "answer", "Answer"),
        (ComponentSchemaAliases.TabItemKey, "content", "Panel Content"),
        (SiteBuilderAliases.ArticleDocumentTypeKey, SiteBuilderAliases.ArticleBody, "Article Text"),
        (FooterBuilderAliases.TextKey, "text", "Text"),
    ];

    private static readonly Guid[] HeadingEditorElements =
    [
        ComponentSchemaAliases.TextSectionContentKey,
        ComponentSchemaAliases.HeroContentKey,
        ComponentSchemaAliases.FeatureGridContentKey,
        ComponentSchemaAliases.CardGridContentKey,
        ComponentSchemaAliases.ContentMediaContentKey,
        ComponentSchemaAliases.CtaBannerContentKey,
        ComponentSchemaAliases.FaqContentKey,
        ComponentSchemaAliases.TestimonialsContentKey,
        ComponentSchemaAliases.StatisticsContentKey,
        ComponentSchemaAliases.LogoCloudContentKey,
        ComponentSchemaAliases.PricingContentKey,
        ComponentSchemaAliases.ImageGalleryContentKey,
        ComponentSchemaAliases.InstagramFeedContentKey,
        ComponentSchemaAliases.IconListContentKey,
        ComponentSchemaAliases.RelatedContentKey,
        ComponentSchemaAliases.VideoEmbedContentKey,
        ComponentSchemaAliases.TabsContentKey,
        ComponentSchemaAliases.TeamContentKey,
        ComponentSchemaAliases.ProcessContentKey,
        ComponentSchemaAliases.CountdownContentKey,
        ComponentSchemaAliases.ScheduleContentKey,
        ComponentSchemaAliases.CaseStudyContentKey,
        ComponentSchemaAliases.MapContentKey,
        ComponentSchemaAliases.InqivoFormContentKey,
        ComponentSchemaAliases.EmbedContentKey,
        ComponentSchemaAliases.HtmlEmbedContentKey,
        ComponentSchemaAliases.SiteMapContentKey,
        ComponentSchemaAliases.CodeContentKey,
        SiteBuilderAliases.ContactFormBlockKey,
        SiteBuilderAliases.NewsletterBlockKey,
        SiteBuilderAliases.SearchResultsBlockKey,
    ];

    /// <summary>Elements where Buttons belong on Content (under heading/description), not Items.</summary>
    private static readonly Guid[] ButtonContentElements =
    [
        ComponentSchemaAliases.TextSectionContentKey,
        ComponentSchemaAliases.HeroContentKey,
        ComponentSchemaAliases.FeatureGridContentKey,
        ComponentSchemaAliases.CardGridContentKey,
        ComponentSchemaAliases.ContentMediaContentKey,
        ComponentSchemaAliases.CtaBannerContentKey,
        ComponentSchemaAliases.PricingPlanKey,
    ];

    /// <summary>
    /// Section content types where eyebrow lives in the Heading editor; the separate field is Advanced/legacy.
    /// </summary>
    internal static readonly Guid[] EyebrowInHeadingElements =
    [
        ComponentSchemaAliases.HeroContentKey,
        ComponentSchemaAliases.FeatureGridContentKey,
        ComponentSchemaAliases.CardGridContentKey,
        ComponentSchemaAliases.ContentMediaContentKey,
        ComponentSchemaAliases.CtaBannerContentKey,
        ComponentSchemaAliases.TeamContentKey,
        ComponentSchemaAliases.ProcessContentKey,
        ComponentSchemaAliases.CountdownContentKey,
        ComponentSchemaAliases.ScheduleContentKey,
        ComponentSchemaAliases.CaseStudyContentKey,
    ];

    /// <summary>Desired Content-tab property order for upgrades (properties not listed stay put).</summary>
    private static readonly (Guid Element, string[] ContentOrder)[] ContentTabLayouts =
    [
        (ComponentSchemaAliases.TextSectionContentKey, ["heading", "introduction", "body", "buttons"]),
        (ComponentSchemaAliases.HeroContentKey, ["heading", "description", "supportingText", "mediaSource", "buttons", "form"]),
        (ComponentSchemaAliases.FeatureGridContentKey, ["heading", "description", "columns", "buttons"]),
        (ComponentSchemaAliases.CardGridContentKey, ["heading", "description", "columns", "buttons"]),
        (ComponentSchemaAliases.ContentMediaContentKey, ["heading", "body", "media", "mediaAlt", "video", "buttons"]),
        (ComponentSchemaAliases.CtaBannerContentKey, ["heading", "description", "media", "mediaAlt", "buttons"]),
        (ComponentSchemaAliases.FaqContentKey, ["heading", "introduction", "allowMultipleOpen", "buttons", "faqStructuredData"]),
        (ComponentSchemaAliases.FaqItemKey, ["question", "answer", "iconKey", "initiallyOpen"]),
        (ComponentSchemaAliases.TabsContentKey, ["heading", "description", "defaultActiveIndex"]),
        (ComponentSchemaAliases.StatisticsContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.LogoCloudContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.TeamContentKey, ["heading", "description", "columns", "buttons"]),
        (ComponentSchemaAliases.TeamMemberKey, ["name", "role", "bio", "photo", "photoAlt", "link", "socialLinks"]),
        (ComponentSchemaAliases.ProcessContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.StepItemKey, ["title", "description", "stepLabel", "iconKey"]),
        (ComponentSchemaAliases.CaseStudyContentKey, ["heading", "description", "columns", "buttons"]),
        (ComponentSchemaAliases.CaseStudyItemKey, ["title", "category", "client", "summary", "result", "image", "imageAlt", "link"]),
        (ComponentSchemaAliases.RelatedContentKey, ["heading", "description", "maxItems", "hideImages", "hideDates", "hideExcerpts", "buttons"]),
        (ComponentSchemaAliases.ImageGalleryContentKey, ["heading", "description", "enableLightbox", "buttons"]),
        (ComponentSchemaAliases.InstagramFeedContentKey, ["heading", "description", "connectionId", "instagramUsername", "maxPosts", "showCaptions", "showInstagramIcon", "showReels", "showFollowButton", "manualPostUrls", "buttons"]),
        (ComponentSchemaAliases.IconListContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.CountdownContentKey, ["heading", "description", "targetDate", "units", "whenEnded", "expiredMessage", "daysLabel", "hoursLabel", "minutesLabel", "secondsLabel", "buttons"]),
        (ComponentSchemaAliases.MapContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.InqivoFormContentKey, ["heading", "description", ComponentSchemaAliases.InqivoFormProperty]),
        (ComponentSchemaAliases.EmbedContentKey, ["heading", "description", "buttons", "embed", "frameTitle"]),
        (ComponentSchemaAliases.HtmlEmbedContentKey, ["heading", "description", "buttons", "html", "frameTitle"]),
        (ComponentSchemaAliases.SiteMapContentKey, ["heading", "description", "startPage", "depth", "showDescriptions", "buttons"]),
        (ComponentSchemaAliases.CodeContentKey, ["heading", "description", "buttons", "code", "language", "fileName", "lineNumbers"]),
        (ComponentSchemaAliases.ScheduleContentKey, ["heading", "description", "buttons"]),
        (ComponentSchemaAliases.ScheduleSessionKey, ["day", "time", "title", "tag", "location", "description", "speaker", "speakerPhoto", "link"]),
        (ComponentSchemaAliases.VideoEmbedContentKey, ["heading", "description", "sourceUrl", "poster", "aspectRatio", "caption", "buttons"]),
        (ComponentSchemaAliases.StatisticItemKey, ["value", "prefix", "suffix", "label", "description", "displayText", "iconKey"]),
        (ComponentSchemaAliases.TabItemKey, ["label", "iconKey", "content", "media", "mediaAlt", "buttons"]),
        (ComponentSchemaAliases.PricingPlanKey, ["name", "description", "price", "currencyCode", "billingPeriod", "displayPriceText", "highlighted", "badge", "features", "yearlyPrice", "yearlyBillingPeriod", "buttons"]),
    ];

    private Task<IDataType> ChoiceAsync(
        Guid key, string name, Guid folderKey, string items, bool allowCustom, List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        // Plain string with nvarchar storage, like Textstring: the swap keeps every stored value.
        _siteDataTypes.EnsureConfiguredEditorAsync(
            key,
            name,
            Constants.PropertyEditors.Aliases.PlainString,
            ChoiceUiAlias,
            folderKey,
            ValueStorageType.Nvarchar,
            new Dictionary<string, object> { ["items"] = items, ["allowCustom"] = allowCustom },
            created,
            skipped,
            cancellationToken);

    private Task<IDataType> BoundedIntegerAsync(
        Guid key, string name, int min, int max, List<string> created, List<string> skipped, CancellationToken cancellationToken, string? editorUiAlias = null) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            key,
            name,
            Constants.PropertyEditors.Aliases.Integer,
            editorUiAlias ?? StarterKitDataTypeCatalog.IntegerUiAlias,
            SchemaFolderCatalog.DtContentKey,
            ValueStorageType.Integer,
            new Dictionary<string, object> { ["min"] = min, ["max"] = max, ["step"] = 1 },
            created,
            skipped,
            cancellationToken);

    private static IReadOnlyDictionary<string, (string Name, string Description)> Labels(params (string Alias, string Name, string Description)[] labels) =>
        labels.ToDictionary(l => l.Alias, l => (l.Name, l.Description), StringComparer.Ordinal);
}
