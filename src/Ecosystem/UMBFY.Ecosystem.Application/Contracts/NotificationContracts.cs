using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Application.Contracts;

public sealed record NotificationPublishRequest(
    string EventType,
    string DedupeKey,
    Guid? OrganizationId = null,
    Guid? UserId = null,
    Guid? InstallationId = null,
    string? PackageId = null,
    string? RelatedEntityType = null,
    string? RelatedEntityId = null,
    string? CorrelationId = null,
    string? PayloadJson = null,
    int PayloadVersion = 1,
    DateTimeOffset? OccurredUtc = null);

public sealed class NotificationEventDto
{
    public required Guid Id { get; init; }

    public required string EventType { get; init; }

    public Guid? OrganizationId { get; init; }

    public Guid? UserId { get; init; }

    public required string DedupeKey { get; init; }

    public required string Status { get; init; }

    public int AttemptCount { get; init; }

    public string? LastErrorCategory { get; init; }

    public string? LastError { get; init; }

    public DateTimeOffset OccurredUtc { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? DeliveredUtc { get; init; }

    public string? CorrelationId { get; init; }

    public IReadOnlyList<NotificationDeliveryDto> Deliveries { get; init; } = [];
}

public sealed class NotificationDeliveryDto
{
    public required Guid Id { get; init; }

    public required Guid NotificationEventId { get; init; }

    public required string Channel { get; init; }

    public required string Recipient { get; init; }

    public required string TemplateKey { get; init; }

    public required string Status { get; init; }

    public int AttemptCount { get; init; }

    public string? FailureCategory { get; init; }

    public string? FailureDetail { get; init; }

    public string? CorrelationId { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? SentUtc { get; init; }
}

public sealed class NotificationPreferenceDto
{
    public required string Category { get; init; }

    public bool EmailEnabled { get; init; }

    public bool Mandatory { get; init; }

    public DateTimeOffset? UpdatedUtc { get; init; }
}

public sealed class NotificationPreferenceUpdateRequest
{
    public required string Category { get; init; }

    public bool EmailEnabled { get; init; }
}

public sealed class OnboardingStatusDto
{
    public bool EmailVerified { get; init; }

    public bool OrganizationExists { get; init; }

    public bool HasActiveEntitlement { get; init; }

    public bool HasRegisteredInstallation { get; init; }

    public bool HasAssignment { get; init; }

    public bool HasActiveLicense { get; init; }

    public int CompletedCount { get; init; }

    public int TotalCount { get; init; }

    public bool IsComplete { get; init; }

    public IReadOnlyList<OnboardingStepDto> Steps { get; init; } = [];
}

public sealed class OnboardingStepDto
{
    public required string Key { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public bool Completed { get; init; }

    public string? Href { get; init; }
}

public sealed class AdminNotificationListItemDto
{
    public required Guid EventId { get; init; }

    public Guid? DeliveryId { get; init; }

    public required string EventType { get; init; }

    public required string Status { get; init; }

    public string? DeliveryStatus { get; init; }

    public string? TemplateKey { get; init; }

    public string? Recipient { get; init; }

    public Guid? OrganizationId { get; init; }

    public Guid? UserId { get; init; }

    public string? DedupeKey { get; init; }

    public int AttemptCount { get; init; }

    public string? LastError { get; init; }

    public DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset? DeliveredUtc { get; init; }
}

public static class NotificationCatalog
{
    public static readonly HashSet<NotificationCategory> MandatoryCategories =
    [
        NotificationCategory.AccountSecurity,
        NotificationCategory.Billing,
        NotificationCategory.Licensing,
        NotificationCategory.Support,
    ];

    public static NotificationCategory CategoryFor(string eventType) =>
        eventType switch
        {
            NotificationEventTypes.AccountRegistered
                or NotificationEventTypes.EmailVerificationRequested
                or NotificationEventTypes.EmailVerified
                or NotificationEventTypes.Welcome => NotificationCategory.AccountSecurity,

            NotificationEventTypes.TrialStarted
                or NotificationEventTypes.TrialEndingSoon
                or NotificationEventTypes.TrialExpired
                or NotificationEventTypes.TrialConverted
                or NotificationEventTypes.SubscriptionStarted
                or NotificationEventTypes.SubscriptionChanged
                or NotificationEventTypes.SubscriptionCancelScheduled
                or NotificationEventTypes.SubscriptionCanceled
                or NotificationEventTypes.SubscriptionRenewed
                or NotificationEventTypes.InvoiceAvailable
                or NotificationEventTypes.PaymentSucceeded
                or NotificationEventTypes.PaymentFailed
                or NotificationEventTypes.GraceStarted
                or NotificationEventTypes.GraceEndingSoon
                or NotificationEventTypes.PaymentRecovered
                or NotificationEventTypes.RefundSucceeded
                or NotificationEventTypes.RefundFailed => NotificationCategory.Billing,

            NotificationEventTypes.EntitlementActivated
                or NotificationEventTypes.EntitlementSuspended
                or NotificationEventTypes.EntitlementRestored
                or NotificationEventTypes.LicenseIssued
                or NotificationEventTypes.LicenseActivated
                or NotificationEventTypes.LicenseSuspended
                or NotificationEventTypes.LicenseExpired
                or NotificationEventTypes.LicenseRestored
                or NotificationEventTypes.LicenseRevoked => NotificationCategory.Licensing,

            NotificationEventTypes.UpdateAvailable
                or NotificationEventTypes.CriticalUpdateAvailable
                or NotificationEventTypes.SecurityUpdateAvailable
                or NotificationEventTypes.PackageUnsupported => NotificationCategory.PackageUpdates,

            NotificationEventTypes.SupportRequestCreated
                or NotificationEventTypes.SupportReplyAdded
                or NotificationEventTypes.SupportStatusChanged
                or NotificationEventTypes.SupportResolved => NotificationCategory.Support,

            _ => NotificationCategory.ProductNews,
        };

    public static string TemplateKeyFor(string eventType) =>
        eventType switch
        {
            NotificationEventTypes.Welcome => "welcome",
            NotificationEventTypes.EmailVerificationRequested => "email-verification",
            NotificationEventTypes.EmailVerified => "email-verified",
            NotificationEventTypes.TrialStarted => "trial-started",
            NotificationEventTypes.TrialEndingSoon => "trial-ending",
            NotificationEventTypes.TrialExpired => "trial-expired",
            NotificationEventTypes.TrialConverted => "trial-converted",
            NotificationEventTypes.SubscriptionStarted => "subscription-started",
            NotificationEventTypes.PaymentFailed => "payment-failed",
            NotificationEventTypes.GraceStarted => "grace-started",
            NotificationEventTypes.GraceEndingSoon => "grace-ending",
            NotificationEventTypes.PaymentRecovered => "payment-recovered",
            NotificationEventTypes.EntitlementSuspended => "entitlement-suspended",
            NotificationEventTypes.LicenseIssued => "license-issued",
            NotificationEventTypes.LicenseActivated => "license-activated",
            NotificationEventTypes.CriticalUpdateAvailable => "critical-update",
            NotificationEventTypes.SecurityUpdateAvailable => "security-update",
            NotificationEventTypes.UpdateAvailable => "update-available",
            NotificationEventTypes.SupportRequestCreated => "support-created",
            NotificationEventTypes.SupportReplyAdded => "support-reply",
            NotificationEventTypes.SupportStatusChanged => "support-status",
            NotificationEventTypes.SupportResolved => "support-resolved",
            _ => eventType.ToLowerInvariant().Replace('_', '-'),
        };

    public static bool IsMandatory(NotificationCategory category) =>
        MandatoryCategories.Contains(category);

    public static bool DefaultEmailEnabled(NotificationCategory category) =>
        category != NotificationCategory.ProductNews;
}
