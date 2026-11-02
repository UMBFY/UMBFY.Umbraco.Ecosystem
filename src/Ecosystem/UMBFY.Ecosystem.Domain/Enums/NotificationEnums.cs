namespace UMBFY.Ecosystem.Domain.Enums;

/// <summary>Lifecycle notification event type keys (string-backed for storage).</summary>
public static class NotificationEventTypes
{
    public const string AccountRegistered = "AccountRegistered";
    public const string EmailVerificationRequested = "EmailVerificationRequested";
    public const string EmailVerified = "EmailVerified";
    public const string Welcome = "Welcome";
    public const string TrialStarted = "TrialStarted";
    public const string TrialEndingSoon = "TrialEndingSoon";
    public const string TrialExpired = "TrialExpired";
    public const string TrialConverted = "TrialConverted";
    public const string SubscriptionStarted = "SubscriptionStarted";
    public const string SubscriptionChanged = "SubscriptionChanged";
    public const string SubscriptionCancelScheduled = "SubscriptionCancelScheduled";
    public const string SubscriptionCanceled = "SubscriptionCanceled";
    public const string SubscriptionRenewed = "SubscriptionRenewed";
    public const string InvoiceAvailable = "InvoiceAvailable";
    public const string PaymentSucceeded = "PaymentSucceeded";
    public const string PaymentFailed = "PaymentFailed";
    public const string GraceStarted = "GraceStarted";
    public const string GraceEndingSoon = "GraceEndingSoon";
    public const string PaymentRecovered = "PaymentRecovered";
    public const string RefundSucceeded = "RefundSucceeded";
    public const string RefundFailed = "RefundFailed";
    public const string EntitlementActivated = "EntitlementActivated";
    public const string EntitlementSuspended = "EntitlementSuspended";
    public const string EntitlementRestored = "EntitlementRestored";
    public const string LicenseIssued = "LicenseIssued";
    public const string LicenseActivated = "LicenseActivated";
    public const string LicenseSuspended = "LicenseSuspended";
    public const string LicenseExpired = "LicenseExpired";
    public const string LicenseRestored = "LicenseRestored";
    public const string LicenseRevoked = "LicenseRevoked";
    public const string UpdateAvailable = "UpdateAvailable";
    public const string CriticalUpdateAvailable = "CriticalUpdateAvailable";
    public const string SecurityUpdateAvailable = "SecurityUpdateAvailable";
    public const string PackageUnsupported = "PackageUnsupported";
    public const string SupportRequestCreated = "SupportRequestCreated";
    public const string SupportReplyAdded = "SupportReplyAdded";
    public const string SupportStatusChanged = "SupportStatusChanged";
    public const string SupportResolved = "SupportResolved";
}

public enum NotificationLifecycleStatus
{
    Pending = 0,
    Processing = 1,
    Delivered = 2,
    Failed = 3,
    Suppressed = 4,
    DeadLetter = 5,
}

public enum NotificationDeliveryStatus
{
    Queued = 0,
    Sending = 1,
    Delivered = 2,
    Failed = 3,
    Skipped = 4,
}

public enum NotificationChannel
{
    Email = 0,
}

public enum NotificationCategory
{
    AccountSecurity = 0,
    Billing = 1,
    Licensing = 2,
    PackageUpdates = 3,
    Support = 4,
    ProductNews = 5,
}

public enum NotificationFailureCategory
{
    ProviderUnavailable = 0,
    AuthenticationFailed = 1,
    InvalidRecipient = 2,
    Rejected = 3,
    TemplateFailure = 4,
    ConfigurationInvalid = 5,
    Unknown = 6,
}
