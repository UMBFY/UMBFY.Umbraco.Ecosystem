using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class BillingNotificationHook
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid? SubscriptionId { get; set; }

    public Guid? DunningCaseId { get; set; }

    public BillingNotificationKind Kind { get; set; }

    public string PayloadKey { get; set; } = string.Empty;

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? DeliveredUtc { get; set; }
}
