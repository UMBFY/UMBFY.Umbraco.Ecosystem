namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>Editor-facing field metadata for each newsletter / CRM provider.</summary>
public sealed record NewsletterProviderField(
    string Alias,
    string Label,
    string Help,
    bool Required,
    string InputType);

/// <summary>One selectable tool in the Newsletter property editor.</summary>
public sealed record NewsletterProviderDescriptor(
    string Id,
    string Name,
    string ListLabel,
    string Accent,
    string Help,
    IReadOnlyList<NewsletterProviderField> Fields);

/// <summary>Shipped providers editors can configure in Website Settings › Marketing (no appsettings required).</summary>
public static class MarketingProviderCatalog
{
    public static IReadOnlyList<NewsletterProviderDescriptor> All { get; } =
    [
        new(
            "mailchimp",
            "Mailchimp",
            "Audience",
            "#FFE01B",
            "API key ends with the data centre, e.g. …-us21.",
            [ApiKey("Mailchimp › Profile › Extras › API keys. Must end with -us21 (or your DC).")]),
        new(
            "brevo",
            "Brevo",
            "List",
            "#0B996E",
            "Brevo (Sendinblue) transactional & marketing lists.",
            [
                ApiKey("Brevo › SMTP & API › API keys."),
                new("doubleOptInTemplateId", "Double opt-in template ID", "Optional. Numeric template id for confirmation emails.", false, "text"),
            ]),
        new(
            "hubspot",
            "HubSpot",
            "Form",
            "#FF7A59",
            "HubSpot Forms API — portal ID and private app token.",
            [
                new("portalId", "Portal / Hub ID", "Settings › Account details › Hub ID (digits only).", true, "text"),
                ApiKey("Private app token with forms access (optional for public forms)."),
            ]),
        new(
            "klaviyo",
            "Klaviyo",
            "List",
            "#2A2A2A",
            "Private API key starting with pk_.",
            [ApiKey("Klaviyo › Settings › API keys — private key (pk_…).")]),
        new(
            "kit",
            "Kit",
            "Form",
            "#FB6970",
            "Kit (ConvertKit) v4 API key.",
            [ApiKey("Kit › Settings › Developer › API keys (v4).")]),
        new(
            "activecampaign",
            "ActiveCampaign",
            "List",
            "#356AE6",
            "API URL and token from Settings › Developer.",
            [
                ApiKey("ActiveCampaign › Settings › Developer › API key."),
                new("url", "API URL", "e.g. https://youraccount.api-us1.com", true, "url"),
            ]),
        new(
            "mailerlite",
            "MailerLite",
            "Group",
            "#09C268",
            "MailerLite classic / new API token.",
            [ApiKey("MailerLite › Integrations › API.")]),
        new(
            "webhook",
            "Webhook",
            "List name",
            "#64748B",
            "POST signups to Zapier, Make, n8n or your CRM.",
            [
                new("url", "Webhook URL", "https endpoint that receives each signup as JSON.", true, "url"),
                new("secret", "Signing secret", "Optional. HMAC-SHA256 shared secret (X-Umbfy-Signature).", false, "password"),
            ]),
    ];

    public static NewsletterProviderDescriptor? Find(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : All.FirstOrDefault(p => string.Equals(p.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    private static NewsletterProviderField ApiKey(string help) =>
        new("apiKey", "API key", help, true, "password");
}
