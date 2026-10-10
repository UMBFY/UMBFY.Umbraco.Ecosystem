using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>schema.org data for a website's home page, built from its settings.</summary>
public static class UmbfyStructuredData
{
    private static readonly JsonSerializerOptions Options = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// An <c>Organization</c> (or <c>LocalBusiness</c> when the site has an address or opening hours)
    /// as JSON-LD, safe to place inside a script element. Opening hours are free text for editors, so
    /// they are shown on the page but not emitted (schema.org needs a strict format).
    /// </summary>
    public static string Organization(string name, string url, string? logoUrl, UmbfyContactDetails contact, IEnumerable<string> profiles)
    {
        JsonObject json = new()
        {
            ["@context"] = "https://schema.org",
            ["@type"] = contact.Address.Count > 0 || contact.OpeningHours.Count > 0 ? "LocalBusiness" : "Organization",
            ["name"] = name,
            ["url"] = url,
        };

        if (!string.IsNullOrWhiteSpace(logoUrl))
        {
            json["logo"] = logoUrl;
            json["image"] = logoUrl;
        }

        if (contact.Email is { } email)
        {
            json["email"] = email;
        }

        if (contact.Phone is { } phone)
        {
            json["telephone"] = phone;
        }

        if (contact.Address.Count > 0)
        {
            json["address"] = new JsonObject
            {
                ["@type"] = "PostalAddress",
                ["streetAddress"] = string.Join(", ", contact.Address),
            };
        }

        JsonArray sameAs = [];
        foreach (string profile in profiles.Where(p => Uri.TryCreate(p, UriKind.Absolute, out Uri? u) && u.Scheme is "https" or "http").Distinct(StringComparer.Ordinal))
        {
            sameAs.Add(profile);
        }

        if (sameAs.Count > 0)
        {
            json["sameAs"] = sameAs;
        }

        // Readable output (no \u002B for "+"), with "<" escaped so a value can never close the script element.
        return json.ToJsonString(Options).Replace("<", "\\u003c", StringComparison.Ordinal);
    }
}
