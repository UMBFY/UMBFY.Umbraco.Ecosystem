using System.Text.RegularExpressions;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>
/// Keeps release notes safe for customer display. Strips HTML; does not allow arbitrary HTML from metadata.
/// </summary>
public static partial class ReleaseNotesSanitizer
{
    /// <summary>Removes HTML tags from release notes. Returns null when empty.</summary>
    public static string? StripHtml(string? markdownOrText)
    {
        if (string.IsNullOrWhiteSpace(markdownOrText))
        {
            return null;
        }

        return HtmlTagRegex().Replace(markdownOrText, string.Empty).Trim();
    }

    [GeneratedRegex("<[^>]*>", RegexOptions.Compiled)]
    private static partial Regex HtmlTagRegex();
}
