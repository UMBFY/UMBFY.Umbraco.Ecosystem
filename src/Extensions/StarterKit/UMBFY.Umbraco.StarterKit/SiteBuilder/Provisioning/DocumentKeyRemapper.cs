using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Provisioning;

/// <summary>
/// Rewrites references to copied documents inside property values (SK-08.5). A cloned site's pages,
/// blocks, links and pickers still point at the source site after <c>IContentService.Copy</c>; every
/// document key found in the map is replaced by the key of its copy, in the same notation it was written
/// in (<c>umb://document/{N}</c>, a dashed key or a 32-character key, upper or lower case). Keys that are
/// not in the map (media, other sites, Global Defaults, block keys) are left alone.
/// </summary>
public static partial class DocumentKeyRemapper
{
    /// <summary>Returns <paramref name="value"/> with every mapped key replaced; the same instance when nothing changed.</summary>
    public static string Remap(string value, IReadOnlyDictionary<Guid, Guid> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        if (string.IsNullOrEmpty(value) || map.Count == 0)
        {
            return value;
        }

        bool changed = false;
        string result = KeyPattern().Replace(value, match =>
        {
            string token = match.Value;
            if (!Guid.TryParse(token, out Guid key) || !map.TryGetValue(key, out Guid replacement))
            {
                return token;
            }

            changed = true;
            string formatted = replacement.ToString(token.Contains('-', StringComparison.Ordinal) ? "D" : "N");
            return token.Any(char.IsUpper) ? formatted.ToUpperInvariant() : formatted;
        });
        return changed ? result : value;
    }

    // A dashed (8-4-4-4-12) or 32-hex key that is not part of a longer hex run.
    [GeneratedRegex(@"(?<![0-9a-fA-F-])(?:[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}|[0-9a-fA-F]{32})(?![0-9a-fA-F-])", RegexOptions.CultureInvariant)]
    private static partial Regex KeyPattern();
}
