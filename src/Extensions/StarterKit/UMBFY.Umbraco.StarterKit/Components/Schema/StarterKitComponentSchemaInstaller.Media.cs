using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.92 Image Gallery and Video Embed: new optional fields (additive), the gallery's Image Shape, and the Video's
/// link moving to the Video Source editor (a file from Media, YouTube or Vimeo). Aliases and stored values stay.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    internal const string VideoSourceName = "UMBFY - Video Source";

    internal const string GalleryButtonsHelp = "Under the images, e.g. \"See more on Instagram\".";

    internal const string GalleryShapeHelp =
        "Shape of every image. Auto: landscape 4:3 (Masonry keeps each image's own shape; Mosaic fills its tiles).";

    internal const string VideoSourceHelp =
        "A video file from Media (.mp4 or .webm), or a YouTube or Vimeo link. Links typed before 0.92 keep working.";

    internal const string VideoButtonsHelp = "Under the video (beside it in Text Beside and Video First), e.g. \"Book a demo\".";

    private async Task EnsureMediaFieldsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        if (_contentTypes.Get(ComponentSchemaAliases.ImageGalleryContentKey) is { } gallery)
        {
            await EnsureMissingPropertiesAsync(gallery, [Prop("buttons", "Buttons", buttonGroup, "content", "Content", 3, GalleryButtonsHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.ImageGallerySettingsKey) is { } gallerySettings)
        {
            // The shared Image Shape picker (Image block, cards): same data type, same values.
            IDataType shape = await _siteDataTypes.EnsureDropdownAsync(
                    SiteBuilderAliases.AspectRatioDataTypeKey, "UMBFY - Aspect Ratio", SchemaFolderCatalog.DtMediaKey,
                    ["auto", "16-9", "4-3", "3-2", "1-1", "3-4", "21-9"], PropertyEditorCatalog.VisualChoice, reconcile: true, created, skipped, cancellationToken, visual: "aspect-ratio")
                .ConfigureAwait(false);
            await EnsureMissingPropertiesAsync(gallerySettings, [Prop("imageShape", "Image Shape", shape, "appearance", "Design", 6, GalleryShapeHelp)], cancellationToken)
                .ConfigureAwait(false);
        }

        if (_contentTypes.Get(ComponentSchemaAliases.VideoEmbedContentKey) is { } video)
        {
            IDataType source = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    SiteBuilderAliases.VideoSourceDataTypeKey,
                    VideoSourceName,
                    Constants.PropertyEditors.Aliases.PlainJson,
                    PropertyEditorCatalog.MediaSource,
                    SchemaFolderCatalog.DtMediaKey,
                    ValueStorageType.Ntext,
                    // The block has its own Poster field, so the editor's poster picker is hidden.
                    new Dictionary<string, object> { ["kinds"] = "video,youtube,vimeo", ["poster"] = false },
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);

            await EnsureMissingPropertiesAsync(
                    video,
                    [
                        FullWidthProp("description", "Description", dts.Description, "content", "Content", 1,
                            "Short text under the heading, above the video."),
                        Prop("buttons", "Buttons", buttonGroup, "content", "Content", 6, VideoButtonsHelp),
                    ],
                    cancellationToken)
                .ConfigureAwait(false);

            // After the save above (the repoint reloads the type; saving the copy held here afterwards would undo it).
            // Only while still on the package's text box (a site's own choice is kept). Stored links stay as they are:
            // the editor and the renderer both read a plain link.
            await RepointPropertyAsync(ComponentSchemaAliases.VideoEmbedContentKey, "sourceUrl", source, [dts.TextBox.Key], created, cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
