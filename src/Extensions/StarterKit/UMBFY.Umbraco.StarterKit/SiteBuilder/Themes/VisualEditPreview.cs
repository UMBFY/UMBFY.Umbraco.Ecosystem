namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Themes;

/// <summary>
/// SK-VE-01: query flag that enables the Visual Editor highlight/select script on a published page.
/// Unlike <see cref="ThemePreviewStore"/> this does not change theme CSS — it only unlocks
/// parent→iframe messaging for block selection. Pages stay noindex while the flag is present.
/// </summary>
public static class VisualEditPreview
{
    public const string QueryKey = "umbfyVisualEdit";
}
