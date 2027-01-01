using System.Text.Json;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

public sealed partial class InqivoLeadsController
{
    [HttpPost("{root:guid}/assignees/search")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Assignees(Guid root, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<AssigneeSearchRequest>(body, out var request) ||
            request.Search.Length > 80 || request.Search.Any(char.IsControl))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        var access = await _management.ResolveOrdinaryAsync(root, LeadGrant.Manage, false, ct);
        if (access is null) return Forbid();
        var result = await _directory.SearchAsync(root, request.Search.Trim(), ct);
        return await _management.ResolveOrdinaryAsync(root, LeadGrant.Manage, false, ct) == access ? Ok(result) : Forbid();
    }

    [HttpGet("{root:guid}/opportunities/{id:guid}/work")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Work(Guid root, Guid id, CancellationToken ct)
    {
        var access = await _management.ResolveOrdinaryAsync(root, LeadGrant.View, false, ct);
        if (access is null) return Forbid();
        var result = _store.GetWork(access, id);
        if (result.Value is not { } work) return ReplyStatus(result.Status);
        var assignee = work.AssignedUserKey is Guid key ? await _directory.FindAsync(root, key, ct) : null;
        if (await _management.ResolveOrdinaryAsync(root, LeadGrant.View, false, ct) != access) return Forbid();
        return Ok(new LeadWorkResponse(work.AssignedUserKey is not null, assignee?.Key, assignee?.DisplayName, LeadManagementMapper.Due(work)));
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/assignment")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Assign(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<AssignLeadRequest>(body, out var request) || !request.Confirmed || request.UserKey == Guid.Empty)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        var access = await _management.ResolveOrdinaryAsync(root, LeadGrant.Manage, false, ct);
        if (access is null) return Forbid();
        if (request.UserKey is Guid key && await _directory.FindAsync(root, key, ct) is null)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            current => current == access ? _store.Assign(current, id, request.ExpectedRevision, request.UserKey)
                : new FormResult<InqivoLeadDto>(FormOperationStatus.Forbidden), ct), LeadManagementMapper.Lead);
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/follow-up")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> FollowUp(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<FollowUpRequest>(body, out var request))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.SetFollowUp(access, id, request.ExpectedRevision, request.FollowUpDate), ct), LeadManagementMapper.Lead);
    }

    [HttpGet("{root:guid}/opportunities/{id:guid}/notes")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> Notes(Guid root, Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!LeadManagementMapper.ValidPage(page, pageSize)) return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.View, false,
            access => _store.ListNotes(access, id, page, pageSize), ct),
            value => new PageResponse<LeadNoteResponse>(value.Total, value.Items.Select(LeadManagementMapper.Note).ToArray()));
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/notes")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> AddNote(Guid root, Guid id, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<AddLeadNoteRequest>(body, out var request))
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecuteAsync(root, LeadGrant.Manage, false,
            access => _store.AddNote(access, id, request.ExpectedRevision, request.Body), ct), LeadManagementMapper.Lead);
    }

    [HttpPost("{root:guid}/opportunities/{id:guid}/notes/{noteId:guid}/erase")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> EraseNote(Guid root, Guid id, Guid noteId, [FromBody] JsonElement body, CancellationToken ct)
    {
        if (!LeadManagementMapper.TryParse<DeleteLeadNoteRequest>(body, out var request) || !request.Confirmed)
            return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        FormSiteAccess? erasedBy = null;
        var result = await _management.ExecutePrivacyAsync(root, access =>
        {
            erasedBy = access;
            return _store.DeleteNote(access, id, noteId, request.ExpectedRevision);
        }, ct);
        if (result.Status != FormOperationStatus.Success)
            return ReplyStatus(result.Status);
        // Never disclose a full CRM record in an unlicensed erasure response.
        return erasedBy is not null && await _management.ResolveOrdinaryAsync(root, LeadGrant.View, false, ct) == erasedBy
            ? Reply(result, LeadManagementMapper.Lead) : NoContent();
    }

    [HttpGet("{root:guid}/erasure-history")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> ErasureHistory(Guid root, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (!LeadManagementMapper.ValidPage(page, pageSize)) return Error(StatusCodes.Status400BadRequest, "invalidRequest");
        return Reply(await _management.ExecutePrivacyAsync(root,
            access => new FormResult<FormPage<InqivoLeadErasureDto>>(FormOperationStatus.Success, _store.ErasureHistory(access, page, pageSize)), ct),
            value => new PageResponse<LeadErasureResponse>(value.Total, value.Items.Select(LeadManagementMapper.Erasure).ToArray()));
    }
}
