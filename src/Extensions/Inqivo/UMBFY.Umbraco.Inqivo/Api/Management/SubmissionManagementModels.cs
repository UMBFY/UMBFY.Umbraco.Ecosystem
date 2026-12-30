using UMBFY.Umbraco.Inqivo.Application.Submissions;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

// List metadata intentionally excludes visitor values, consent text and idempotency keys.
public sealed record SubmissionSummaryResponse(Guid Id, Guid FormId, Guid FormVersionId, string FormName, int VersionNumber, DateTime AcceptedUtc);
public sealed record SubmissionFieldResponse(Guid FieldId, string Label, string Kind, IReadOnlyList<string> Values)
{
    public override string ToString() => nameof(SubmissionFieldResponse);
}
public sealed record SubmissionConsentResponse(Guid FieldId, bool Granted, string Label, string HelpText);
public sealed record SubmissionDetailResponse(SubmissionSummaryResponse Summary, IReadOnlyList<SubmissionFieldResponse> Fields,
    IReadOnlyList<SubmissionConsentResponse> Consents)
{
    public override string ToString() => nameof(SubmissionDetailResponse);
}

internal static class SubmissionManagementMapper
{
    internal static SubmissionSummaryResponse Summary(InboxSummary summary) => new(summary.Id, summary.FormId,
        summary.FormVersionId, summary.FormName, summary.VersionNumber, summary.AcceptedUtc);
    internal static SubmissionDetailResponse Detail(InboxDetail detail) => new(Summary(detail.Summary),
        detail.Fields.Select(field => new SubmissionFieldResponse(field.FieldId, field.Label, field.Kind, field.Values)).ToArray(),
        detail.Consents.Select(consent => new SubmissionConsentResponse(consent.FieldId, consent.Granted, consent.Label, consent.HelpText)).ToArray());
}
