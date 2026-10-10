using System.Net;
using System.Text;

namespace UMBFY.Umbraco.StarterKit.Components.Rendering;

/// <summary>
/// <c>srcset</c>/<c>sizes</c> for raster images served from the Umbraco media library. Widths are
/// requested through Umbraco's built-in ImageSharp middleware (<c>?width=</c>), so no crops need
/// configuring. SVG, external and already-processed URLs are left untouched.
/// </summary>
public static class ResponsiveImages
{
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

            sb.Append(url).Append("?width=").Append(width).Append(' ').Append(width).Append('w');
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
