using Microsoft.AspNetCore.Http;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Design;

/// <summary>
/// The motion runtime (SK-08.4.6): a small script that reveals animated components. Blocks render before
/// the layout's &lt;head&gt;, so an animated block flags the request and the head then includes the
/// script; pages without animations never load it.
/// </summary>
public static class UmbfyMotion
{
    internal const string ItemKey = "umbfy:motion";

    public const string ScriptFile = "umbfy-motion.js";

    public static void Require(HttpContext http) => http.Items[ItemKey] = true;

    public static bool IsRequired(HttpContext? http) => http?.Items.ContainsKey(ItemKey) == true;

    /// <summary>
    /// A classic (not deferred) script in the head: it marks the document before first paint so animated
    /// content starts in its "before" state without flashing, then reveals it. Without JavaScript the
    /// marker is never set and everything stays visible.
    /// </summary>
    public static string ScriptTag() => "<script src=\"" + StarterKitConstants.StaticAssetsPath + ScriptFile + "\"></script>";
}
