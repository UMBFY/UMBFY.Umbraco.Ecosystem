using UMBFY.Umbraco.Inqivo.Domain.Submissions;

namespace UMBFY.Umbraco.Inqivo.Application.Submissions;

/// <summary>Trusted site context, created by the server-side renderer scope resolver,
/// not from a posted site ID. The public transport is a separate boundary.</summary>
internal sealed record SubmissionSite(Guid SiteRootKey);

internal sealed record SubmissionAttempt(
    Guid FormId, Guid FormVersionId, Guid IdempotencyKey, IReadOnlyList<SubmissionFieldInput>? Fields);

internal enum SubmissionStatus
{
    Accepted,
    AlreadyAccepted,
    Unavailable,
    StaleVersion,
    Invalid,
    IdempotencyConflict,
    InvalidStoredDefinition,
}

internal sealed record SubmissionReceipt(Guid Id, DateTime AcceptedUtc);
internal sealed record SubmissionResult(
    SubmissionStatus Status, SubmissionReceipt? Receipt = null, IReadOnlyList<SubmissionIssue>? Issues = null);

internal interface ISubmissionStore
{
    SubmissionResult Accept(SubmissionSite site, SubmissionAttempt attempt);
}
