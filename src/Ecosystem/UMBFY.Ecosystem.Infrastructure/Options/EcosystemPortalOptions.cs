namespace UMBFY.Ecosystem.Infrastructure.Options;

public sealed class EcosystemPortalOptions
{
    public const string SectionName = "Ecosystem:Portal";

    /// <summary>Symmetric JWT signing key. Required in Production (min 32 chars).</summary>
    public string JwtSigningKey { get; set; } = string.Empty;

    public string JwtIssuer { get; set; } = "umbfy-ecosystem";

    public string JwtAudience { get; set; } = "umbfy-portal";

    /// <summary>Short-lived access token lifetime (minutes).</summary>
    public int AccessTokenMinutes { get; set; } = 30;

    /// <summary>Refresh session lifetime (days).</summary>
    public int RefreshTokenDays { get; set; } = 14;

    public int MaxFailedLoginAttempts { get; set; } = 5;

    public int LockoutMinutes { get; set; } = 15;

    public int EmailVerificationHours { get; set; } = 24;

    public int PasswordResetHours { get; set; } = 1;

    /// <summary>Public portal origin used in email links, e.g. https://portal.umbfy.com</summary>
    public string PublicPortalBaseUrl { get; set; } = string.Empty;

    public bool EnableDemoSeed { get; set; }
}

public sealed class EcosystemEmailOptions
{
    public const string SectionName = "Ecosystem:Email";

    /// <summary>When empty in Production, email sending fails honestly. Critical readiness: Production must set Provider.</summary>
    public string Provider { get; set; } = string.Empty;

    public string FromAddress { get; set; } = "noreply@umbfy.com";

    public string FromName { get; set; } = "UMBFY";

    public string SupportUrl { get; set; } = string.Empty;

    public string DocsUrl { get; set; } = string.Empty;

    /// <summary>Optional SMTP host when Provider=Smtp.</summary>
    public string? SmtpHost { get; set; }

    public int SmtpPort { get; set; } = 587;

    public string? SmtpUsername { get; set; }

    public string? SmtpPassword { get; set; }

    public bool SmtpEnableSsl { get; set; } = true;
}

public sealed class EcosystemNotificationOptions
{
    public const string SectionName = "Ecosystem:Notifications";

    public int[] TrialEndingDays { get; set; } = [7, 3, 1];

    public int GraceEndingSoonDays { get; set; } = 2;

    public int MaxDeliveryAttempts { get; set; } = 8;
}
