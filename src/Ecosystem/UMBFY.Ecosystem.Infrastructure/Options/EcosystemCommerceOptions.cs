namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemCommerceOptions
{
    public const string SectionName = "Ecosystem:Commerce";

    /// <summary>Payment provider: Test or Stripe.</summary>
    public string Provider { get; set; } = "Test";

    public string StripeSecretKey { get; set; } = string.Empty;

    public string StripeWebhookSecret { get; set; } = string.Empty;

    public string StripePublishableKey { get; set; } = string.Empty;

    public int PastDueGraceDays { get; set; } = 7;

    public bool TrialOncePerProductPerOrg { get; set; } = true;

    public string PublicPortalBaseUrl { get; set; } = string.Empty;

    public bool EnableDemoCatalogSeed { get; set; }

    /// <summary>HMAC key for test webhook signature validation.</summary>
    public string TestWebhookSecret { get; set; } = "test-webhook-secret";
}
