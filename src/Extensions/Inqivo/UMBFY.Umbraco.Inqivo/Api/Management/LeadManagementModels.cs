using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

public sealed record ContactSummaryResponse(Guid Id, string DisplayName, DateTime UpdatedUtc)
{
    public override string ToString() => nameof(ContactSummaryResponse);
}
public sealed record ContactDetailResponse(Guid Id, string DisplayName, string? Email, string? Phone, DateTime UpdatedUtc, bool SourceOwned = false)
{
    public override string ToString() => nameof(ContactDetailResponse);
}
public sealed record LeadResponse(Guid Id, string DisplayName, Guid? ContactId, string Status, int Revision, DateTime UpdatedUtc, bool SourceOwned = false)
{
    public override string ToString() => nameof(LeadResponse);
}
public sealed record LeadListResponse(Guid Id, string DisplayName, Guid? ContactId, string Status, int Revision, DateTime UpdatedUtc,
    bool HasAssignment, bool AssignedToMe, DateOnly? FollowUpDate)
{
    public override string ToString() => nameof(LeadListResponse);
}
public sealed record LeadActivityResponse(Guid Id, int Revision, Guid ActorKey, string Kind, string? PreviousStatus, string CurrentStatus, DateTime OccurredUtc);
public sealed record LeadSubmissionResponse(Guid SubmissionId, Guid FormId, string FormName, DateTime AcceptedUtc);
public sealed record LeadSearchRequest(int Page, int PageSize, string Search, string? Status, string? WorkFilter = null)
{
    public override string ToString() => nameof(LeadSearchRequest);
}
public sealed record CreateContactRequest(string DisplayName, string? Email, string? Phone)
{
    public override string ToString() => nameof(CreateContactRequest);
}
public sealed record UpdateContactRequest(string DisplayName, string? Email, string? Phone, DateTime ExpectedUpdatedUtc)
{
    public override string ToString() => nameof(UpdateContactRequest);
}
public sealed record CreateLeadRequest(string DisplayName, Guid? ContactId)
{
    public override string ToString() => nameof(CreateLeadRequest);
}
public sealed record UpdateLeadRequest(string DisplayName, Guid? ContactId, string Status, int ExpectedRevision)
{
    public override string ToString() => nameof(UpdateLeadRequest);
}
public sealed record DeleteContactRequest(bool Confirmed, DateTime ExpectedUpdatedUtc);
public sealed record DeleteLeadRequest(bool Confirmed, int ExpectedRevision);
public sealed record LinkLeadSubmissionRequest(Guid FormId, Guid SubmissionId, bool Confirmed);

public sealed record AssignLeadRequest(Guid? UserKey, int ExpectedRevision, bool Confirmed);
public sealed record FollowUpRequest(DateOnly? FollowUpDate, int ExpectedRevision);
public sealed record AddLeadNoteRequest(string Body, int ExpectedRevision)
{
    public override string ToString() => nameof(AddLeadNoteRequest);
}
public sealed record DeleteLeadNoteRequest(int ExpectedRevision, bool Confirmed);
public sealed record AssigneeSearchRequest(string Search)
{
    public override string ToString() => nameof(AssigneeSearchRequest);
}
public sealed record LeadNoteResponse(Guid Id, Guid ActorKey, string Body, DateTime CreatedUtc)
{
    public override string ToString() => nameof(LeadNoteResponse);
}
public sealed record LeadErasureResponse(Guid Id, Guid ActorKey, string Kind, DateTime OccurredUtc);
public sealed record LeadWorkResponse(bool HasAssignment, Guid? AssigneeKey, string? AssigneeName, DateOnly? FollowUpDate)
{
    public override string ToString() => nameof(LeadWorkResponse);
}

internal static class LeadManagementMapper
{
    private static readonly JsonSerializerOptions RequestOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        MaxDepth = 5,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    internal static bool TryParse<T>(JsonElement body, [NotNullWhen(true)] out T? request) where T : class
    {
        request = null;
        if (body.ValueKind != JsonValueKind.Object || body.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() != body.EnumerateObject().Count())
            return false;
        try
        {
            request = body.Deserialize<T>(RequestOptions);
            return request is not null;
        }
        catch (JsonException) { return false; }
    }

    internal static bool TryStatus(string? value, out LeadStatus status)
    {
        status = value switch
        {
            "new" => LeadStatus.New,
            "contacted" => LeadStatus.Contacted,
            "qualified" => LeadStatus.Qualified,
            "won" => LeadStatus.Won,
            "lost" => LeadStatus.Lost,
            _ => (LeadStatus)(-1),
        };
        return Enum.IsDefined(status);
    }

    internal static bool TryWorkFilter(string? value, out LeadWorkFilter filter)
    {
        filter = value switch
        {
            null or "all" => LeadWorkFilter.All,
            "mine" => LeadWorkFilter.Mine,
            "unassigned" => LeadWorkFilter.Unassigned,
            "upcoming" => LeadWorkFilter.Upcoming,
            "overdue" => LeadWorkFilter.Overdue,
            _ => (LeadWorkFilter)(-1),
        };
        return Enum.IsDefined(filter);
    }
    internal static DateOnly? Due(InqivoLeadWorkDto? work) =>
        work?.FollowUpDueUtc is DateTime due ? DateOnly.FromDateTime(due) : null;
    internal static LeadNoteResponse Note(InqivoLeadNoteDto row) => new(row.Id, row.ActorKey, row.Body, Utc(row.CreatedUtc));
    internal static LeadErasureResponse Erasure(InqivoLeadErasureDto row) =>
        new(row.Id, row.ActorKey, JsonNamingPolicy.CamelCase.ConvertName(((LeadErasureKind)row.Kind).ToString()), Utc(row.OccurredUtc));

    internal static string StatusName(int status) => JsonNamingPolicy.CamelCase.ConvertName(((LeadStatus)status).ToString());
    internal static bool ValidPage(int page, int pageSize) => page is >= 1 and <= 100_000 && pageSize is >= 1 and <= 100;
    internal static bool ValidSearch(LeadSearchRequest request) => ValidPage(request.Page, request.PageSize)
        && request.Search is not null && request.Search.Length <= 200 && !request.Search.Any(char.IsControl);
    internal static ContactSummaryResponse ContactSummary(InqivoContactDto row) =>
        new(row.Id, row.DisplayName, Utc(row.UpdatedUtc));
    internal static ContactDetailResponse Contact(InqivoContactDto row) =>
        new(row.Id, row.DisplayName, row.Email, row.Phone, Utc(row.UpdatedUtc), row.SourceOwned);
    internal static LeadResponse Lead(InqivoLeadDto row) =>
        new(row.Id, row.DisplayName, row.ContactId, StatusName(row.Status), row.Revision, Utc(row.UpdatedUtc), row.SourceOwned);
    internal static LeadActivityResponse Activity(InqivoLeadActivityDto row) =>
        new(row.Id, row.Revision, row.ActorKey, JsonNamingPolicy.CamelCase.ConvertName(((LeadActivityKind)row.Kind).ToString()),
            row.PreviousStatus is int previous ? StatusName(previous) : null, StatusName(row.CurrentStatus), Utc(row.OccurredUtc));
    internal static LeadSubmissionResponse Submission(LeadSubmissionRow row) =>
        new(row.SubmissionId, row.FormId, row.FormName, Utc(row.AcceptedUtc));
    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
