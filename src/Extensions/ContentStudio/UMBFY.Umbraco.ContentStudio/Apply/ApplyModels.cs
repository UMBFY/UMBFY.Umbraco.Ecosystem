namespace UMBFY.Umbraco.ContentStudio.Apply;

public sealed class ApplyPreflightView
{
    public required Guid ProposalId { get; init; }
    public required int ProposalRevision { get; init; }
    public required Guid ContentKey { get; init; }
    public required string Culture { get; init; }
    public required int AcceptedCount { get; init; }
    public required bool CanApply { get; init; }
    public required bool DraftOnly { get; init; }
    public string? BlockingReason { get; init; }
    public required IReadOnlyList<ApplyConflictView> Conflicts { get; init; }
}

public sealed class ApplyConflictView
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public Guid? ProposalItemId { get; init; }
    public string? PropertyAlias { get; init; }
}

public sealed class ApplyRequest
{
    public int ExpectedRevision { get; set; }
    public string? IdempotencyKey { get; set; }
}

public sealed class ApplyOutcomeView
{
    public required Guid ApplyId { get; init; }
    public required string Kind { get; init; }
    public required string Outcome { get; init; }
    public required Guid ProposalId { get; init; }
    public required int ProposalRevision { get; init; }
    public required Guid ContentKey { get; init; }
    public required string Culture { get; init; }
    public required string BeforeContentVersionId { get; init; }
    public required string AfterContentVersionId { get; init; }
    public required bool BookkeepingIncomplete { get; init; }
    public required bool ValuesRetained { get; init; }
    public DateTime? RevertAvailableUntilUtc { get; init; }
    public required bool RevertAvailable { get; init; }
    public required DateTime CreatedUtc { get; init; }
    public DateTime? CompletedUtc { get; init; }
    public string? FailureKind { get; init; }
    public string? FailureMessage { get; init; }
    public required IReadOnlyList<ApplyItemOutcomeView> Items { get; init; }
    public required bool IdempotentReplay { get; init; }
}

public sealed class ApplyItemOutcomeView
{
    public required Guid Id { get; init; }
    public required Guid ProposalItemId { get; init; }
    public required string PropertyAlias { get; init; }
    public required string Role { get; init; }
    public required string Culture { get; init; }
    public required string ItemOutcome { get; init; }
    public required string BeforeValueHash { get; init; }
    public required string AfterValueHash { get; init; }
    public bool HasRetainedValues { get; init; }
}

public sealed class RevertAvailabilityView
{
    public required Guid ApplyId { get; init; }
    public required bool Available { get; init; }
    public required bool ValuesRetained { get; init; }
    public DateTime? RevertAvailableUntilUtc { get; init; }
    public string? UnavailableReason { get; init; }
    public required int EligibleCount { get; init; }
    public required int ConflictCount { get; init; }
    public required IReadOnlyList<RevertFieldView> Fields { get; init; }
}

public sealed class RevertFieldView
{
    public required Guid ApplyItemId { get; init; }
    public required string PropertyAlias { get; init; }
    public required string Role { get; init; }
    public required bool Eligible { get; init; }
    public required bool Conflict { get; init; }
    public string? Reason { get; init; }
}

public sealed class RevertPreflightView
{
    public required Guid ApplyId { get; init; }
    public required bool CanRevert { get; init; }
    public required bool DraftOnly { get; init; }
    public string? BlockingReason { get; init; }
    public required RevertAvailabilityView Availability { get; init; }
}

public sealed class RevertRequest
{
    public string? IdempotencyKey { get; set; }
}

public sealed class ApplyHistoryView
{
    public required IReadOnlyList<ApplyOutcomeView> Items { get; init; }
    public required int Total { get; init; }
    public required int Skip { get; init; }
    public required int Take { get; init; }
}

public class ApplyServiceException : Exception
{
    public ApplyServiceException(string message) : base(message)
    {
    }
}

public sealed class ApplyNotFoundException : ApplyServiceException
{
    public ApplyNotFoundException() : base("Apply operation was not found.")
    {
    }
}

public sealed class ApplyForbiddenException : ApplyServiceException
{
    public ApplyForbiddenException(string message) : base(message)
    {
    }
}

public sealed class ApplyConflictException : ApplyServiceException
{
    public ApplyConflictException(string message) : base(message)
    {
    }
}

public sealed class ApplyValidationException : ApplyServiceException
{
    public ApplyValidationException(string message) : base(message)
    {
    }
}

public sealed class ApplyStaleException : ApplyServiceException
{
    public ApplyStaleException(string message) : base(message)
    {
    }
}

public sealed class ApplyRetentionExpiredException : ApplyServiceException
{
    public ApplyRetentionExpiredException(string message) : base(message)
    {
    }
}
