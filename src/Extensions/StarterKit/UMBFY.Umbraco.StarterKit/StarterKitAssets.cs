using System.Reflection;

namespace UMBFY.Umbraco.StarterKit;

/// <summary>
/// URLs of the package's own front-end files (<c>umbfy-site.css</c>, <c>umbfy-enhance.js</c>…), stamped with the
/// package version.
/// </summary>
/// <remarks>
/// #268: these files are served from fixed paths with no <c>Cache-Control</c>, so a browser may reuse a copy
/// heuristically. Without a version in the URL, a returning visitor could get the new markup of an upgraded
/// package with the old stylesheet or script. Every tag the package writes goes through <see cref="Url"/>, and
/// <c>umbfy-enhance.js</c> passes its own query on to the scripts it imports. A module is evaluated once per URL,
/// so a page must never reach one script by two different URLs.
/// </remarks>
public static class StarterKitAssets
{
    /// <summary>The package version, without build metadata: <c>0.105.0</c>.</summary>
    public static string Version { get; } =
        typeof(StarterKitAssets).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? typeof(StarterKitAssets).Assembly.GetName().Version?.ToString(3)
        ?? "0";

    /// <summary><c>/App_Plugins/UMBFY.StarterKit/{fileName}?v={Version}</c>.</summary>
    public static string Url(string fileName) =>
        StarterKitConstants.StaticAssetsPath + fileName + "?v=" + Uri.EscapeDataString(Version);
}
