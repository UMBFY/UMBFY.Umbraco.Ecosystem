using System.Net;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// <c>srcset</c>/<c>sizes</c> for raster images served from the Umbraco media library. Widths are
/// requested through Umbraco's built-in ImageSharp middleware, so no crops need configuring. SVG, external and
/// already-processed URLs are left untouched.
/// </summary>
/// <remarks>
/// In a site the URLs come from Umbraco's <c>IImageUrlGenerator</c> (see <see cref="UseUrlGenerator"/>), which signs
/// them when <c>Umbraco:CMS:Imaging:HMACSecretKey</c> is set; ImageSharp rejects unsigned resize requests (HTTP 400)
/// on such sites. Without a generator (tests, tools) the plain <c>?width=</c> form is used.
/// </remarks>
public static class ResponsiveImages
{
    private static Func<string, int, string?>? _widthUrl;

    /// <summary>Builds each width's URL with the given generator (called once at startup).</summary>
    public static void UseUrlGenerator(Func<string, int, string?>? widthUrl) => _widthUrl = widthUrl;

    /// <summary>The URL of <paramref name="url"/> resized to <paramref name="width"/> pixels.</summary>
    public static string WidthUrl(string url, int width) => WidthUrl(url, width, _widthUrl);

    internal static string WidthUrl(string url, int width, Func<string, int, string?>? generator) =>
        generator?.Invoke(url, width) is { Length: > 0 } generated
            ? generated
            : url + "?width=" + width.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public const string Full = "(min-width: 80rem) 80rem, 100vw";
    public const string Half = "(min-width: 48rem) 50vw, 100vw";
    public const string Card = "(min-width: 64rem) 33vw, (min-width: 40rem) 50vw, 100vw";
    public const string Thumbnail = "(min-width: 48rem) 25vw, 50vw";

    private static readonly int[] Widths = [480, 768, 1024, 1440, 1920];
    private static readonly string[] RasterExtensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>Returns <c> srcset="…" sizes="…"</c> (leading space, HTML-encoded) or an empty string.</summary>
    public static string Attributes(string? url, string sizes, int? maxWidth = null)
    {
        string? srcset = SrcSet(url, maxWidth);
        return srcset is null
            ? string.Empty
            : " srcset=\"" + WebUtility.HtmlEncode(srcset) + "\" sizes=\"" + WebUtility.HtmlEncode(sizes) + "\"";
    }

    public static string? SrcSet(string? url, int? maxWidth = null)
    {
        if (!IsResizable(url))
        {
            return null;
        }

        int[] widths = Widths.Where(w => maxWidth is not > 0 || w <= maxWidth).ToArray();
        if (widths.Length == 0)
        {
            return null;
        }

        StringBuilder sb = new();
        foreach (int width in widths)
        {
            if (sb.Length > 0)
            {
                sb.Append(", ");
            }

            sb.Append(WidthUrl(url!, width)).Append(' ').Append(width).Append('w');
        }

        return sb.ToString();
    }

    internal static bool IsResizable(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("/media/", StringComparison.OrdinalIgnoreCase) ||
            url.Contains('?', StringComparison.Ordinal) || url.Contains('#', StringComparison.Ordinal))
        {
            return false;
        }

        return RasterExtensions.Any(ext => url.EndsWith(ext, StringComparison.OrdinalIgnoreCase));
    }
}
