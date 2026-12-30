using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Leads;
using UMBFY.Umbraco.Inqivo.Domain.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/leads")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(16 * 1024)]
public sealed partial class InqivoLeadsController(IContentService contentService, IServiceProvider services) : ManagementApiControllerBase
{
    private readonly LeadManagement _management = services.GetRequiredService<LeadManagement>();
    private readonly ILeadAccessResolver _access = services.GetRequiredService<ILeadAccessResolver>();
    private readonly NPocoLeadStore _store = services.GetRequiredService<NPocoLeadStore>();
    private readonly LeadAssigneeDirectory _directory = services.GetRequiredService<LeadAssigneeDirectory>();

    [HttpGet("sites")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Sites([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!_access.CanView())
            return Forbid();
        if (!LeadManagementMapper.ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        var allowed = new List<SiteRootResponse>();
#pragma warning disable CS0618
        var roots = contentService.GetRootContent();
#pragma warning restore CS0618
        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            if (await _access.ResolveAsync(root.Key, LeadGrant.View, ct) is not null)
                allowed.Add(new(root.Key, root.Name ?? string.Empty));
        }
        if (!_access.CanView())
            return Forbid();
        return Ok(new PageResponse<SiteRootResponse>(allowed.Count, allowed
            .OrderBy(site => site.Name, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.Key)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray()));
    }

    [HttpGet("{root:guid}/access")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Access(Guid root, CancellationToken ct) =>
        Reply(await _management.CapabilitiesAsync(root, ct), value => value);

    // Search bodies keep contact/lead names out of URLs and query-string logs.
    [HttpPost("{root:guid}/contacts/search")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Contacts(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<LeadSearchRequest>(body, out var request) || !LeadManagementMapper.ValidSearch(request) || request.Status is not null || request.WorkFilter is not null)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.View, false,
            access => new FormResult<FormPage<InqivoContactDto>>(FormOperationStatus.Success,
                _store.ListContacts(access, request.Page, request.PageSize, request.Search.Trim())), ct),
            value => new PageResponse<ContactSummaryResponse>(value.Total, value.Items.Select(LeadManagementMapper.ContactSummary).ToArray()));
    }

    [HttpPost("{root:guid}/opportunities/search")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Leads(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<LeadSearchRequest>(body, out var request) || !LeadManagementMapper.ValidSearch(request))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        if (!LeadManagementMapper.TryWorkFilter(request.WorkFilter, out var workFilter))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        LeadStatus? filter = null;
        if (request.Status is not null)
        {
            if (!LeadManagementMapper.TryStatus(request.Status, out var status))
                return Error(StatusCodes.Status400BadRequest, "invalidRequest");
            filter = status;
        }
        return Reply(await _management.ExecuteAsync(root, LeadGrant.View, false, access =>
        {
            var rows = _store.ListLeads(access, request.Page, request.PageSize, request.Search.Trim(), filter, workFilter);
            var summaries = rows.Items.Select(row =>
            {
                var work = _store.GetWork(access, row.Id).Value;
                var lead = LeadManagementMapper.Lead(row);
                return new LeadListResponse(lead.Id, lead.DisplayName, lead.ContactId, lead.Status, lead.Revision,
                    lead.UpdatedUtc, work?.AssignedUserKey is not null, work?.AssignedUserKey == access.ActorKey,
                    LeadManagementMapper.Due(work));
            }).ToArray();
            return new FormResult<PageResponse<LeadListResponse>>(FormOperationStatus.Success, new(rows.Total, summaries));
        }, ct), value => value);
    }

    [HttpGet("{root:guid}/contacts/{id:guid}")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Contact(Guid root, Guid id, CancellationToken ct) =>
        Reply(await _management.ExecuteAsync(root, LeadGrant.View, false, access => _store.GetContact(access, id), ct), LeadManagementMapper.Contact);

    [HttpGet("{root:guid}/opportunities/{id:guid}")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Lead(Guid root, Guid id, CancellationToken ct) =>
        Reply(await _management.ExecuteAsync(root, LeadGrant.View, false, access => _store.GetLead(access, id), ct), LeadManagementMapper.Lead);

    [HttpPost("{root:guid}/contacts")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> CreateContact(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<CreateContactRequest>(body, out var request))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.CreateContact(access, request.DisplayName, request.Email, request.Phone), ct), LeadManagementMapper.Contact);
    }

    [HttpPost("{root:guid}/contacts/{id:guid}/update")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> UpdateContact(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<UpdateContactRequest>(body, out var request) || request.ExpectedUpdatedUtc.Kind != DateTimeKind.Utc)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.UpdateContact(access, id, request.ExpectedUpdatedUtc, request.DisplayName, request.Email, request.Phone), ct), LeadManagementMapper.Contact);
    }

    [HttpPost("{root:guid}/opportunities")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> CreateLead(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<CreateLeadRequest>(body, out var request))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.CreateLead(access, request.DisplayName, request.ContactId), ct), LeadManagementMapper.Lead);
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/update")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> UpdateLead(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<UpdateLeadRequest>(body, out var request) || !LeadManagementMapper.TryStatus(request.Status, out var status))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.UpdateLead(access, id, request.ExpectedRevision, request.DisplayName, request.ContactId, status), ct), LeadManagementMapper.Lead);
    }

    [HttpGet("{root:guid}/opportunities/{id:guid}/activity")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Activity(Guid root, Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!LeadManagementMapper.ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.View, false, access =>
            _store.GetLead(access, id).Status == FormOperationStatus.Success
                ? new FormResult<FormPage<InqivoLeadActivityDto>>(FormOperationStatus.Success, _store.History(access, id, page, pageSize))
                : new(FormOperationStatus.NotFound), ct),
            value => new PageResponse<LeadActivityResponse>(value.Total, value.Items.Select(LeadManagementMapper.Activity).ToArray()));
    }

    [HttpGet("{root:guid}/opportunities/{id:guid}/submissions")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Submissions(Guid root, Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!LeadManagementMapper.ValidPage(page, pageSize))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.View, true,
            access => _store.ListAssociations(access, id, page, pageSize), ct),
            value => new PageResponse<LeadSubmissionResponse>(value.Total, value.Items.Select(LeadManagementMapper.Submission).ToArray()));
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/link")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Link(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<LinkLeadSubmissionRequest>(body, out var request) || !request.Confirmed)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return ReplyStatus(await _management.ExecuteStatusAsync(root, LeadGrant.Manage, true,
            access => _store.LinkSubmission(access, id, request.FormId, request.SubmissionId), ct));
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/unlink")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Unlink(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<LinkLeadSubmissionRequest>(body, out var request) || !request.Confirmed)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return ReplyStatus(await _management.ExecuteStatusAsync(root, LeadGrant.Manage, true,
            access => _store.UnlinkSubmission(access, id, request.FormId, request.SubmissionId), ct));
    }

    [HttpPost("{root:guid}/contacts/{id:guid}/erase")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> EraseContact(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<DeleteContactRequest>(body, out var request) || !request.Confirmed
            || request.ExpectedUpdatedUtc.Kind != DateTimeKind.Utc)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return ReplyStatus(await _management.ExecuteStatusAsync(root, LeadGrant.Delete, false,
            access => _store.DeleteContact(access, id, request.ExpectedUpdatedUtc), ct));
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/erase")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> EraseLead(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<DeleteLeadRequest>(body, out var request) || !request.Confirmed)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return ReplyStatus(await _management.ExecuteStatusAsync(root, LeadGrant.Delete, false,
            access => _store.DeleteLead(access, id, request.ExpectedRevision), ct));
    }

    private IActionResult Reply<T, TResponse>(FormResult<T> result, Func<T, TResponse> map) where T : class =>
        result.Status == FormOperationStatus.Success && result.Value is not null ? Ok(map(result.Value)) : ReplyStatus(result.Status);

    private IActionResult ReplyStatus(FormOperationStatus status) => status switch
    {
        FormOperationStatus.Success => NoContent(),
        FormOperationStatus.Forbidden => Forbid(),
        FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidRequest"),
        FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
        FormOperationStatus.Conflict => Error(StatusCodes.Status409Conflict, "leadConflict"),
        FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "storedDefinitionUnavailable"),
        _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
    };

    private ObjectResult Error(int status, string code) => StatusCode(status, new FormErrorResponse(code, []));
}
