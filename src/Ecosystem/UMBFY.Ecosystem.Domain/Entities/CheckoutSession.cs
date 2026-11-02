using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class CheckoutSession
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid ProductId { get; set; }

    public Guid PlanId { get; set; }

    public Guid PriceId { get; set; }

    public Guid UserId { get; set; }

    public PaymentProviderKind Provider { get; set; }

    public string? ProviderSessionReference { get; set; }

    public required string Status { get; set; }

    public string? CheckoutUrl { get; set; }

    public string? ClientReference { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset ExpiresUtc { get; set; }

    public DateTimeOffset? CompletedUtc { get; set; }
}
