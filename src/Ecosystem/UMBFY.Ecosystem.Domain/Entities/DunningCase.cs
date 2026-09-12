using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class DunningCase
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid SubscriptionId { get; set; }

    public Guid? InvoiceId { get; set; }

    public DunningCaseStatus Status { get; set; } = DunningCaseStatus.Open;

    public DateTimeOffset FailureStartedUtc { get; set; }

    public int AttemptCount { get; set; }

    public DateTimeOffset? LastAttemptUtc { get; set; }

    public DateTimeOffset? NextAttemptUtc { get; set; }

    public DateTimeOffset? GraceEndsUtc { get; set; }

    public DateTimeOffset? ResolvedUtc { get; set; }

    public string? FailureCategory { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }
}
