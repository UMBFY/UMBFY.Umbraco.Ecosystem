using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.91 Team, Process, Case Studies and Page Listing: new optional fields (additive), the photo shape and sort
/// choices, member social links and hand-picked pages.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string TeamButtonsHelp = "Under the members (beside them in Side by Side), e.g. \"Join the team\".";
    internal const string ProcessButtonsHelp = "Under the steps (beside them in Side by Side), e.g. \"Book a call\".";
    internal const string CaseStudyButtonsHelp = "Under the projects, e.g. \"See all our work\".";
    internal const string ListingButtonsHelp = "Under the pages, e.g. \"All news\" linking to the news page.";

    internal const string SocialLinksHelp =
        "Optional, up to 6: LinkedIn, X, GitHub, Instagram and other profiles, an email (mailto:) or a website. Known sites show their name; others show the link's title.";

    internal const string PhotoShapeHelp = "Square (default), Portrait (taller, 4:5) or Round. Round Photos is always round.";

    internal const string ListingPagesHelp =
        "Optional: pick the pages to show, in this order. When set, \"List Pages Below\" is ignored.";

    internal const string ListingSortHelp =
        "Automatic (default): newest first when every page has a date, else page order. Hand-picked pages keep their order unless you choose one here.";

    internal const string ListingSortItems =
        "auto|Automatic,newest|Newest first,oldest|Oldest first,title|Title (A–Z),tree|Page order";

    private async Task EnsureListingFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.TeamContentKey) is { } team)
        {
            await EnsureMissingPropertiesAsync(team, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 3, TeamButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.TeamSettingsKey) is { } teamSettings)
        {
            IDataType photoShape = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.PhotoShapeDataTypeKey, "UMBFY - Photo Shape", SchemaFolderCatalog.DtThemeAppearanceKey,
                    TeamLayout.PhotoShapes, PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "photo-shape")
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(teamSettings, [Prop("photoShape", "Photo Shape", photoShape, "appearance", "Design", 6, PhotoShapeHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.TeamMemberKey) is { } member)
        {
            IDataType socialLinks = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    SiteBuilderAliases.SocialLinksDataTypeKey,
                    "UMBFY - Member Links",
                    Constants.PropertyEditors.Aliases.MultiUrlPicker,
                    StarterKitDataTypeCatalog.MultiUrlPickerUiAlias,
                    SchemaFolderCatalog.DtContentKey,
                    ValueStorageType.Ntext,
                    new Dictionary<string, object> { ["minNumber"] = 0, ["maxNumber"] = 6 },
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(member, [Prop("socialLinks", "Social Links", socialLinks, "content", "Content", 6, SocialLinksHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.ProcessContentKey) is { } process)
        {
            await EnsureMissingPropertiesAsync(process, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 2, ProcessButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CaseStudyContentKey) is { } caseStudies)
        {
            await EnsureMissingPropertiesAsync(caseStudies, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 3, CaseStudyButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.CaseStudyItemKey) is { } project)
        {
            await EnsureMissingPropertiesAsync(
                    project,
                    [Prop("result", "Key Result", dts.TextBox, "content", "Content", 4, "Optional headline result, e.g. \"+42% online bookings\". Shown highlighted.")],
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.RelatedContentKey) is { } listing)
        {
            IDataType pages = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    SiteBuilderAliases.ListingPagesDataTypeKey,
                    "UMBFY - Pages (up to 24)",
                    Constants.PropertyEditors.Aliases.MultiNodeTreePicker,
                    StarterKitDataTypeCatalog.ContentPickerUiAlias,
                    SchemaFolderCatalog.DtContentKey,
                    ValueStorageType.Ntext,
                    new Dictionary<string, object>
                    {
                        ["startNode"] = new Dictionary<string, object> { ["type"] = "content" },
                        ["minNumber"] = 0,
                        ["maxNumber"] = 24,
                        ["ignoreUserStartNodes"] = false,
                    },
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
            IDataType sort = await ChoiceAsync(
                    SiteBuilderAliases.ListingSortDataTypeKey, "UMBFY - Page Order", SchemaFolderCatalog.DtContentKey, ListingSortItems, false, created, skipped, cancellationToken)
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(
                    listing,
                    [
                        Prop("pages", "Or Pick Pages", pages, "items", "Items", 1, ListingPagesHelp),
                        Prop("sortOrder", "Order", sort, "items", "Items", 2, ListingSortHelp),
                        Prop("hideImages", "Hide Images", dts.TrueFalse, "content", "Content", 4, "No images (Titles Only never shows them)."),
                        Prop("hideDates", "Hide Dates", dts.TrueFalse, "content", "Content", 5, "No publish dates."),
                        Prop("hideExcerpts", "Hide Excerpts", dts.TrueFalse, "content", "Content", 6, "No summary under the titles."),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 7, ListingButtonsHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
