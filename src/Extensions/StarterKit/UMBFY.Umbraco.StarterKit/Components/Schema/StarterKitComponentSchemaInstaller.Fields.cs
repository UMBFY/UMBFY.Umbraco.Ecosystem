using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// SK-08.12.6 component field review: free-text fields that only accept a few values become Choices (stored as text,
/// so existing values are untouched and stay editable), numbers get the bounds the renderer already enforces, and
/// fields whose meaning was unclear get names and help text. Aliases never change.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    public const string ChoiceUiAlias = "Umbfy.StarterKit.PropertyEditorUi.Choice";

    /// <summary>Video shapes the renderer accepts ("w:h"); "Other…" keeps any w:h an editor typed before.</summary>
    internal const string VideoRatioItems = "16:9|Widescreen (16:9),4:3|Classic (4:3),1:1|Square (1:1),21:9|Cinema (21:9),9:16|Vertical (9:16)";

    /// <summary>Platforms with a known icon (SocialLinkModels.KnownPlatforms).</summary>
    internal const string SocialPlatformItems =
        "linkedin|LinkedIn,x|X (Twitter),facebook|Facebook,instagram|Instagram,youtube|YouTube,github|GitHub,mastodon|Mastodon,bluesky|Bluesky,custom|Other website";

    internal const string CurrencyItems = "USD|US dollar (USD),EUR|Euro (EUR),GBP|Pound sterling (GBP),INR|Indian rupee (INR),AUD|Australian dollar (AUD),CAD|Canadian dollar (CAD),CHF|Swiss franc (CHF),JPY|Japanese yen (JPY),SEK|Swedish krona (SEK),DKK|Danish krone (DKK),NOK|Norwegian krone (NOK),NZD|New Zealand dollar (NZD),SGD|Singapore dollar (SGD),AED|UAE dirham (AED),HKD|Hong Kong dollar (HKD),ZAR|South African rand (ZAR),BRL|Brazilian real (BRL),MXN|Mexican peso (MXN),PLN|Polish złoty (PLN),CZK|Czech koruna (CZK)";

    /// <summary>Names and help text per element (package-owned types only; aliases unchanged).</summary>
    internal static readonly IReadOnlyList<(Guid ElementKey, IReadOnlyDictionary<string, (string Name, string Description)> Labels)> ContentLabels =
    [
        (ComponentSchemaAliases.CardGridContentKey, Labels(
            ("columns", "Columns", "Cards per row on desktops (1–6, default 3). Grid Layout in the settings can set tablets and phones too."))),
        (ComponentSchemaAliases.FeatureGridContentKey, Labels(
            ("columns", "Columns", "Features per row on desktops (1–6, default 3). Grid Layout in the settings can set tablets and phones too."))),
        (ComponentSchemaAliases.StatisticItemKey, Labels(
            ("value", "Number", "The figure, e.g. 98.5. Used when Display Text is empty."),
            ("prefix", "Before the Number", "e.g. \"$\" or \"+\"."),
            ("suffix", "After the Number", "e.g. \"%\" or \"k\"."),
            ("label", "Label", "What the number counts, e.g. \"Happy clients\"."),
            ("description", "Description", "Optional line below the label."),
            ("displayText", "Display Text", "Shown instead of the number when it is not a plain figure, e.g. \"24/7\"."))),
        (ComponentSchemaAliases.PricingPlanKey, Labels(
            ("currencyCode", "Currency", "Currency of the price (ISO code). Defaults to USD."),
            ("billingPeriod", "Billing Period", "e.g. \"per month\" or \"one-off\"."),
            ("displayPriceText", "Price Text", "Shown instead of the price, e.g. \"Free\" or \"Contact us\"."),
            ("highlighted", "Highlight This Plan", "Gives the plan the featured look."))),
        (ComponentSchemaAliases.TestimonialItemKey, Labels(
            ("rating", "Rating", "Stars out of 5. Empty: no stars."))),
        (ComponentSchemaAliases.RelatedContentKey, Labels(
            ("maxItems", "Number of Items", "How many pages to show (1–24, default 6)."))),
        (ComponentSchemaAliases.VideoEmbedContentKey, Labels(
            ("sourceUrl", "Video Link", "YouTube or Vimeo link. The player loads only when the visitor presses play if a poster is set."),
            ("aspectRatio", "Shape", "Shape of the player. Default: widescreen 16:9."))),
        (ComponentSchemaAliases.TabsContentKey, Labels(
            ("defaultActiveIndex", "Open Tab", "Number of the tab that is open first (1 = first tab)."))),
        (ComponentSchemaAliases.FaqItemKey, Labels(
            ("anchorId", "Anchor Id", "Lets you link straight to this question, e.g. \"refunds\" → page#refunds."))),
        (ComponentSchemaAliases.ImageGalleryContentKey, Labels(
            ("items", "Images with Captions", "Images with their own alt text and caption, shown first."),
            ("images", "More Images", "Quick add: images without captions (alt text comes from the media item)."))),
        (ComponentSchemaAliases.SocialLinkKey, Labels(
            ("platformId", "Platform", "Picks the icon. \"Other website\" shows a generic link icon."))),
    ];

    private async Task RefineComponentFieldsAsync(StarterKitDataTypeSet dts, List<string> created, List<string> skipped, CancellationToken cancellationToken)
    {
        IDataType videoRatio = await ChoiceAsync(SiteBuilderAliases.VideoRatioDataTypeKey, "UMBFY - Video Shape", SchemaFolderCatalog.DtMediaKey, VideoRatioItems, true, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType platform = await ChoiceAsync(SiteBuilderAliases.SocialPlatformDataTypeKey, "UMBFY - Social Platform", SchemaFolderCatalog.DtContentKey, SocialPlatformItems, false, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType currency = await ChoiceAsync(SiteBuilderAliases.CurrencyDataTypeKey, "UMBFY - Currency", SchemaFolderCatalog.DtContentKey, CurrencyItems, true, created, skipped, cancellationToken).ConfigureAwait(false);

        IDataType columns = await BoundedIntegerAsync(SiteBuilderAliases.GridColumnsDataTypeKey, "UMBFY - Grid Columns", 1, 6, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType rating = await BoundedIntegerAsync(SiteBuilderAliases.RatingDataTypeKey, "UMBFY - Rating", 1, 5, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType itemCount = await BoundedIntegerAsync(SiteBuilderAliases.ItemCountDataTypeKey, "UMBFY - Number of Items", 1, 24, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType pageSize = await BoundedIntegerAsync(SiteBuilderAliases.PageSizeDataTypeKey, "UMBFY - Results per Page", 1, 50, created, skipped, cancellationToken).ConfigureAwait(false);
        IDataType tabNumber = await BoundedIntegerAsync(SiteBuilderAliases.TabNumberDataTypeKey, "UMBFY - Tab Number", 1, 20, created, skipped, cancellationToken).ConfigureAwait(false);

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
            (ComponentSchemaAliases.TestimonialItemKey, "rating", rating, integer),
            (ComponentSchemaAliases.RelatedContentKey, "maxItems", itemCount, integer),
            (SiteBuilderAliases.SearchResultsBlockKey, "pageSize", pageSize, integer),
            (ComponentSchemaAliases.TabsContentKey, "defaultActiveIndex", tabNumber, integer),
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
        Guid key, string name, int min, int max, List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            key,
            name,
            Constants.PropertyEditors.Aliases.Integer,
            StarterKitDataTypeCatalog.IntegerUiAlias,
            SchemaFolderCatalog.DtContentKey,
            ValueStorageType.Integer,
            new Dictionary<string, object> { ["min"] = min, ["max"] = max, ["step"] = 1 },
            created,
            skipped,
            cancellationToken);

    private static IReadOnlyDictionary<string, (string Name, string Description)> Labels(params (string Alias, string Name, string Description)[] labels) =>
        labels.ToDictionary(l => l.Alias, l => (l.Name, l.Description), StringComparer.Ordinal);
}
