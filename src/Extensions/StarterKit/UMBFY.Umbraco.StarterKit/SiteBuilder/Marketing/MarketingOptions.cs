namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>
/// Marketing integrations (<c>UMBFY:StarterKit:Marketing</c>). Connections hold the API keys, so they
/// live in configuration (appsettings, environment variables, Key Vault), never in content: editors
/// only choose a connection and a list.
/// </summary>
/// <example>
/// <code>
/// "UMBFY": { "StarterKit": { "Marketing": { "Connections": {
///   "mailchimp": { "Provider": "mailchimp", "ApiKey": "…-us21" },
///   "crm":       { "Provider": "hubspot", "PortalId": "1234567", "ApiKey": "pat-…" }
/// } } } }
/// </code>
/// </example>
public sealed class StarterKitMarketingOptions
{
    /// <summary>Named connections; the name is what editors choose in Website Settings › Marketing.</summary>
    public IDictionary<string, MarketingConnectionOptions> Connections { get; set; } =
        new Dictionary<string, MarketingConnectionOptions>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Time allowed for one call to a marketing tool (default 10 seconds).</summary>
    public int TimeoutSeconds { get; set; } = 10;

    /// <summary>Keep a record of every signup (consent proof and retries). Default true.</summary>
    public bool StoreSignups { get; set; } = true;

    /// <summary>Signups that could not be delivered are retried this many times (default 5, every 10 minutes).</summary>
    public int MaxDeliveryAttempts { get; set; } = 5;

    /// <summary>Maximum signups per visitor (IP) within <see cref="RateLimitWindowMinutes"/>.</summary>
    public int MaxSignupsPerWindow { get; set; } = 5;

    public int RateLimitWindowMinutes { get; set; } = 10;
}

/// <summary>One marketing tool account.</summary>
public sealed class MarketingConnectionOptions
{
    /// <summary>
    /// <c>mailchimp</c>, <c>brevo</c>, <c>hubspot</c>, <c>klaviyo</c>, <c>kit</c>, <c>activecampaign</c>,
    /// <c>mailerlite</c> or <c>webhook</c>.
    /// </summary>
    public string Provider { get; set; } = string.Empty;

    /// <summary>Name shown to editors (defaults to the connection name).</summary>
    public string? DisplayName { get; set; }

    /// <summary>API key or private app token. Never sent to the browser or logged.</summary>
    public string? ApiKey { get; set; }

    /// <summary>ActiveCampaign: the API URL (https://account.api-us1.com). Webhook: the URL to post to.</summary>
    public string? Url { get; set; }

    /// <summary>HubSpot: the portal (hub) ID.</summary>
    public string? PortalId { get; set; }

    /// <summary>Brevo: the template id of the double opt-in confirmation email.</summary>
    public string? DoubleOptInTemplateId { get; set; }

    /// <summary>Webhook: shared secret used to sign each request (HMAC-SHA256).</summary>
    public string? Secret { get; set; }
}
