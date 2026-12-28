using UMBFY.Umbraco.StarterKit.Components.Marketing;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Rich text from the Umbraco RTE is authored by trusted backoffice users, but is still passed
/// through a defensive sanitizer (no scripts, embeds, forms, inline handlers or script URLs)
/// so a pasted snippet can never execute on the public site.
/// </summary>
public static class RichText
{
    public static string Sanitize(string? html) =>
        string.IsNullOrWhiteSpace(html) ? string.Empty : MarketingMarkupRenderer.SanitizeBasicHtml(html);
}
