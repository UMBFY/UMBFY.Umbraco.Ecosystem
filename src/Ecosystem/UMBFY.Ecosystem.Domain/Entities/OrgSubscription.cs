using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Organization commercial subscription.</summary>
public sealed class OrgSubscription
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ProductId { get; set; }

    public Guid PlanId { get; set; }

    public Guid PriceId { get; set; }

    public SubscriptionStatus Status { get; set; } = SubscriptionStatus.Pending;

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderCustomerReference { get; set; }

    public string? ProviderSubscriptionReference { get; set; }

    public string? ProviderCheckoutSessionReference { get; set; }

    public DateTimeOffset? StartedUtc { get; set; }

    public DateTimeOffset? CurrentPeriodStartUtc { get; set; }

    public DateTimeOffset? CurrentPeriodEndUtc { get; set; }

    public DateTimeOffset? CancelRequestedUtc { get; set; }

    public DateTimeOffset? EffectiveEndUtc { get; set; }

    public DateTimeOffset? CanceledUtc { get; set; }

    public DateTimeOffset? TrialEndsUtc { get; set; }

    /// <summary>Scheduled plan change (e.g. downgrade at period end).</summary>
    public Guid? PendingPlanId { get; set; }

    public Guid? PendingPriceId { get; set; }

    public DateTimeOffset? PendingChangeEffectiveUtc { get; set; }

    public string? ProviderChangeReference { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
