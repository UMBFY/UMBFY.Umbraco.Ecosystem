using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// The pictures Umbraco shows for the package's blocks in the Block Grid "Add block" picker. They are SVGs shipped in
/// the package (<c>Client/public/block-thumbnails</c>, drawn by <c>tools/block-thumbnails/generate.py</c>). A picture or
/// card colour a site chose itself for a package block is kept; only the package's own values are written.
/// </summary>
internal static class BlockThumbnails
{
    /// <summary>Served path of the folder; Umbraco stores the full path in the Block Grid configuration.</summary>
    public const string Folder = StarterKitConstants.StaticAssetsPath + "block-thumbnails/";

    /// <summary>The card colour behind the package pictures (UMBFY navy, the pictures' own ground).</summary>
    public const string BackgroundColor = "#0f1b3d";

    public static string Url(string file) => Folder + file + ".svg";

    /// <summary>True for a picture the package wrote, so a newer package may replace it.</summary>
    public static bool IsPackageThumbnail(string? path) =>
        path is not null && path.StartsWith(Folder, StringComparison.OrdinalIgnoreCase);

    /// <summary>Sets the picture and card colour of a package block, keeping what a site chose itself.</summary>
    public static void Apply(JsonObject node, string? packageThumbnail, JsonObject? stored)
    {
        string? storedThumbnail = Text(stored, "thumbnail");
        string? storedBackground = Text(stored, "backgroundColor");
        string? storedIconColor = Text(stored, "iconColor");
        bool siteThumbnail = !string.IsNullOrWhiteSpace(storedThumbnail) && !IsPackageThumbnail(storedThumbnail);

        string? thumbnail = siteThumbnail ? storedThumbnail : packageThumbnail;
        if (!string.IsNullOrWhiteSpace(thumbnail))
        {
            node["thumbnail"] = thumbnail;
        }

        // A colour the site chose wins; otherwise the package colour goes with the package picture.
        string? background = !string.IsNullOrWhiteSpace(storedBackground)
                             && !string.Equals(storedBackground, BackgroundColor, StringComparison.OrdinalIgnoreCase)
            ? storedBackground
            : siteThumbnail || packageThumbnail is null ? null : BackgroundColor;
        if (background is not null)
        {
            node["backgroundColor"] = background;
        }

        if (!string.IsNullOrWhiteSpace(storedIconColor))
        {
            node["iconColor"] = storedIconColor;
        }
    }

    private static string? Text(JsonObject? node, string key) =>
        node?[key] is JsonValue value && value.TryGetValue(out string? text) ? text : null;
}
