using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

/// <summary>
/// Validates relative asset paths under the package-owned namespace.
/// </summary>
public static class AssetPathValidation
{
    public const string ThemesPrefix = "themes/";
    public const string PreviewsPrefix = "previews/";
    public const string ManifestsPrefix = "manifests/";
    public const string FontsPrefix = "fonts/";

    private static readonly Regex SafeRelativePath = new(
        @"^(themes|previews|manifests|active|fonts)/[a-zA-Z0-9._\-/]+$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".css",
        ".js",
        ".json",
        ".woff2",
        ".woff",
    };

    public static string NormalizeRelativePath(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string normalized = path.Replace('\\', '/').Trim().TrimStart('/');

        if (normalized.Contains("..", StringComparison.Ordinal) ||
            normalized.Contains(':', StringComparison.Ordinal) ||
            normalized.Contains('\0', StringComparison.Ordinal) ||
            !SafeRelativePath.IsMatch(normalized))
        {
            throw new InvalidOperationException("Unsafe asset path rejected.");
        }

        string extension = Path.GetExtension(normalized);
        if (!AllowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException($"Asset extension '{extension}' is not allowed.");
        }

        return normalized;
    }

    public static string ThemeCssRelativePath(string fileName) =>
        NormalizeRelativePath(ThemesPrefix + fileName);

    /// <summary>Theme Designer Custom JavaScript, published only when <c>AllowThemeScripts</c> is on.</summary>
    public static string ThemeScriptRelativePath(string fileName) =>
        NormalizeRelativePath(ThemesPrefix + fileName);

    /// <summary>Self-hosted web fonts (Theme Designer, font hosting "self").</summary>
    public static string FontRelativePath(string fileName) =>
        NormalizeRelativePath(FontsPrefix + fileName);

    public static string PreviewCssRelativePath(string previewId, string fileName) =>
        NormalizeRelativePath($"{PreviewsPrefix}{SanitizeSegment(previewId)}/{fileName}");

    public static string RevisionManifestRelativePath(string themeId, Guid revisionId) =>
        NormalizeRelativePath($"{ManifestsPrefix}{SanitizeSegment(themeId)}/{revisionId:N}.json");

    public static string ActivePointerRelativePath(string siteScopeId) =>
        NormalizeRelativePath($"active/{SanitizeSegment(siteScopeId)}.json");

    public static string SanitizeSegment(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        char[] buffer = new char[value.Length];
        int n = 0;
        foreach (char c in value.Trim())
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_')
            {
                buffer[n++] = c;
            }
            else if (c is ':' or '/')
            {
                buffer[n++] = '_';
            }
        }

        if (n == 0)
        {
            throw new InvalidOperationException("Path segment is empty after sanitization.");
        }

        return new string(buffer, 0, n);
    }
}
