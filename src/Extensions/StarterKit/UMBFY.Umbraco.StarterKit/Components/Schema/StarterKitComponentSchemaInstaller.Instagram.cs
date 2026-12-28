using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Instagram Feed: set up like the other media blocks. Buttons, the shared Image Shape picker, Grid Layout, and the
/// Show switches on by default (the renderer already treated an unsaved switch as on; the editor now shows it so).
/// The element pair itself is created with the other marketing components, so it gets the shared heading and chrome.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string InstagramButtonsHelp = "Under the posts and the Follow button, e.g. \"See more of our work\".";

    internal const string InstagramShapeHelp =
        "Shape of every post. Square (1:1) is how Instagram shows them; Masonry keeps each post's own shape.";

    internal static readonly string[] InstagramToggleAliases = ["showCaptions", "showInstagramIcon", "showReels", "showFollowButton"];

    private async Task EnsureInstagramFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.InstagramFeedContentKey) is { } feed)
        {
            await EnsureMissingPropertiesAsync(feed, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 10, InstagramButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);

            IDataType toggleOn = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    SiteBuilderAliases.ToggleOnDataTypeKey, "UMBFY - Toggle (on by default)", Constants.PropertyEditors.Aliases.Boolean,
                    StarterKitDataTypeCatalog.ToggleUiAlias, SchemaFolderCatalog.DtContentKey, ValueStorageType.Integer,
                    new Dictionary<string, object> { ["default"] = true },
                    created, skipped, cancellationToken)
                .ConfigureAwait(false);

            // After the save above. Same storage (integer), so saved choices stay; only while on the package's
            // True/False (a site's own data type is kept).
            foreach (string alias in InstagramToggleAliases)
            {
                await RepointPropertyAsync(ComponentSchemaAliases.InstagramFeedContentKey, alias, toggleOn, [dts.TrueFalse.Key], created, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (_contentTypes.Get(ComponentSchemaAliases.InstagramFeedSettingsKey) is { } settings)
        {
            // The shared Image Shape picker (Gallery, Image block, cards): same data type, same values.
            IDataType shape = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.AspectRatioDataTypeKey, "UMBFY - Aspect Ratio", SchemaFolderCatalog.DtMediaKey,
                    ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "aspect-ratio")
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(settings, [Prop("imageShape", "Image Shape", shape, "appearance", "Design", 6, InstagramShapeHelp)], cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
