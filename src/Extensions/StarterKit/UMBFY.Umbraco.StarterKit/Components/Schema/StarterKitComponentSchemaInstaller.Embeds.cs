using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.97 Safe Embed and Code Block: the frame size and loading choices, the code language, line wrapping and Buttons.
/// The element pairs are created with the other marketing components (shared heading and chrome).
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string EmbedAddressHelp =
        "Paste the address of the page to embed (https), or the provider's embed code: only the iframe's address is used, " +
        "everything else is dropped. Only approved hosts are shown (Calendly, Google Forms, Typeform, Microsoft Forms, " +
        "Tally, Vimeo, Spotify, Figma, Loom, Power BI and more); a developer can approve others in appsettings.";

    internal const string EmbedTitleHelp = "Describes the embedded content for screen readers, e.g. \"Booking calendar\". Empty uses the heading.";

    internal const string EmbedSizeItems =
        "16-9|Widescreen (16:9),4-3|Classic (4:3),1-1|Square (1:1),21-9|Cinema (21:9),short|Fixed height: short,medium|Fixed height: medium,tall|Fixed height: tall";

    internal const string EmbedLoadItems = "click|Click to load,auto|Load automatically";

    internal const string EmbedLoadHelp =
        "Click to load (default): nothing is requested from the provider until the visitor presses the button, so no " +
        "third-party cookies before they choose. Load automatically shows it straight away.";

    internal const string HtmlEmbedHelp =
        "Paste the provider's widget code exactly as given (weather, reviews, booking, chat, maps), scripts included. It runs " +
        "in an isolated frame that cannot read this site, its visitors' logins or the backoffice. Only administrators can " +
        "add or change it. For a plain iframe from an approved provider, Safe Embed is the simpler choice.";

    internal const string HtmlEmbedSizeItems = "auto|Fit content," + EmbedSizeItems;

    internal const string CodeHelp = "Shown exactly as typed (indentation kept) and never run. Up to 20,000 characters.";

    private async Task EnsureEmbedFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.EmbedContentKey) is { } embed)
        {
            await EnsureMissingPropertiesAsync(embed, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, "Under the embedded content, e.g. \"Prefer email? Contact us\".")], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.EmbedSettingsKey) is { } embedSettings)
        {
            IDataType size = await ChoiceAsync(
                    SiteBuilderAliases.EmbedSizeDataTypeKey, "UMBFY - Embed Size", SchemaFolderCatalog.DtThemeAppearanceKey, EmbedSizeItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType load = await ChoiceAsync(
                    SiteBuilderAliases.EmbedLoadDataTypeKey, "UMBFY - Embed Loading", SchemaFolderCatalog.DtThemeAppearanceKey, EmbedLoadItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    embedSettings,
                    [
                        Prop("embedSize", "Size", size, "appearance", "Design", 6, "The frame's shape, or a fixed height for forms and calendars that scroll inside."),
                        Prop("embedLoad", "Loading", load, "appearance", "Design", 7, EmbedLoadHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.HtmlEmbedContentKey) is { } htmlEmbed)
        {
            await EnsureMissingPropertiesAsync(htmlEmbed, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, "Under the widget, e.g. \"See all reviews\".")], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.HtmlEmbedSettingsKey) is { } htmlEmbedSettings)
        {
            IDataType size = await ChoiceAsync(
                    SiteBuilderAliases.HtmlEmbedSizeDataTypeKey, "UMBFY - HTML Embed Size", SchemaFolderCatalog.DtThemeAppearanceKey, HtmlEmbedSizeItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            IDataType load = await ChoiceAsync(
                    SiteBuilderAliases.EmbedLoadDataTypeKey, "UMBFY - Embed Loading", SchemaFolderCatalog.DtThemeAppearanceKey, EmbedLoadItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    htmlEmbedSettings,
                    [
                        Prop("embedSize", "Size", size, "appearance", "Design", 6, "Fit content (default) grows the frame to the widget's height; or pick a shape or fixed height."),
                        Prop("embedLoad", "Loading", load, "appearance", "Design", 7, EmbedLoadHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CodeContentKey) is { } code)
        {
            IDataType language = await ChoiceAsync(
                    SiteBuilderAliases.CodeLanguageDataTypeKey, "UMBFY - Code Language", SchemaFolderCatalog.DtContentKey,
                    string.Join(",", CodeLayout.Languages.Select(l => l.Id + "|" + l.Name)), false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    code,
                    [
                        Prop("language", "Language", language, "content", "Content", 4, "Shown above the code and used for its language class."),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, "Under the code (beside it in Text Beside Code), e.g. \"Read the docs\"."),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CodeSettingsKey) is { } codeSettings)
        {
            await EnsureMissingPropertiesAsync(
                    codeSettings,
                    [Prop("wrapLines", "Wrap Long Lines", dts.TrueFalse, "appearance", "Design", 6, "Wrap long lines instead of scrolling sideways.")],
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
