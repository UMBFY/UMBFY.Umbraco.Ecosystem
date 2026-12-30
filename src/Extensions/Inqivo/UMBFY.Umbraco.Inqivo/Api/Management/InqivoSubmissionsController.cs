using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/submissions")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InqivoSubmissionsController(IContentService contentService, IServiceProvider services) : ManagementApiControllerBase
{
    private readonly SubmissionInbox _inbox = services.GetRequiredService<SubmissionInbox>();
    private readonly ISubmissionAccessResolver _access = services.GetRequiredService<ISubmissionAccessResolver>();
    private readonly ISubmissionExportAccessResolver _exportAccess = services.GetRequiredService<ISubmissionExportAccessResolver>();
    private readonly SubmissionCsvExport _export = services.GetRequiredService<SubmissionCsvExport>();
    private readonly ISubmissionDeleteAccessResolver _deleteAccess = services.GetRequiredService<ISubmissionDeleteAccessResolver>();
    private readonly SubmissionErasure _erasure = services.GetRequiredService<SubmissionErasure>();

    [HttpGet("sites")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<SiteRootResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Sites([FromQuery] int page = 1, [FromQuery] int pageSize = 25, CancellationToken ct = default)
    {
        if (!_access.CanRead())
            return Forbid();
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 100)
            return Error(StatusCodes.Status400BadRequest, "invalidPage");
        var allowed = new List<SiteRootResponse>();
#pragma warning disable CS0618
        var roots = contentService.GetRootContent();
#pragma warning restore CS0618
        foreach (var root in roots)
        {
            ct.ThrowIfCancellationRequested();
            if (await _access.ResolveReadAsync(root.Key, ct) is not null)
                allowed.Add(new(root.Key, root.Name ?? string.Empty));
        }
        if (!_access.CanRead())
            return Forbid();
        return Ok(new PageResponse<SiteRootResponse>(allowed.Count, allowed
            .OrderBy(site => site.Name, StringComparer.OrdinalIgnoreCase).ThenBy(site => site.Key)
            .Skip((page - 1) * pageSize).Take(pageSize).ToArray()));
    }

    [HttpGet("{root:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<SubmissionSummaryResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid root, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        [FromQuery] Guid? formId = null, [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? before = null, CancellationToken ct = default) =>
        Reply(await _inbox.ListAsync(root, new(page, pageSize, formId, from, before), ct),
            value => new PageResponse<SubmissionSummaryResponse>(value.Total, value.Items.Select(SubmissionManagementMapper.Summary).ToArray()));

    [HttpGet("{root:guid}/{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SubmissionDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail(Guid root, Guid id, CancellationToken ct) =>
        Reply(await _inbox.DetailAsync(root, id, ct), SubmissionManagementMapper.Detail);

    [HttpGet("{root:guid}/export-access")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> ExportAccess(Guid root, CancellationToken ct)
    {
        if (await _access.ResolveReadAsync(root, ct) is null)
            return Forbid();
        return Ok(new { allowed = await _exportAccess.ResolveExportAsync(root, ct) is not null });
    }

    [HttpGet("{root:guid}/export")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(Guid root, [FromQuery] Guid formId,
        [FromQuery] DateOnly? from = null, [FromQuery] DateOnly? before = null, CancellationToken ct = default)
    {
        var result = await _export.ExportAsync(root, new(formId, from, before), ct);
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return result.Status switch
        {
            SubmissionExportStatus.Success when result.Content is not null => File(result.Content, "text/csv; charset=utf-8", "inqivo-submissions.csv"),
            SubmissionExportStatus.Forbidden => Forbid(),
            SubmissionExportStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidFilters"),
            SubmissionExportStatus.TooLarge => Error(StatusCodes.Status413PayloadTooLarge, "exportLimit"),
            SubmissionExportStatus.Unavailable => Error(StatusCodes.Status409Conflict, "storedSubmissionUnavailable"),
            _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
        };
    }

    [HttpGet("{root:guid}/delete-access")]
    [MapToApiVersion("1.0")]
    public async Task<IActionResult> DeleteAccess(Guid root, CancellationToken ct)
    {
        if (await _access.ResolveReadAsync(root, ct) is null)
            return Forbid();
        return Ok(new { allowed = await _deleteAccess.ResolveDeleteAsync(root, ct) is not null });
    }

    [HttpPost("{root:guid}/{id:guid}/erase")]
    [MapToApiVersion("1.0")]
    [Consumes("application/json")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Erase(Guid root, Guid id, [FromBody] EraseSubmissionRequest request, CancellationToken ct)
    {
        var status = await _erasure.EraseAsync(root, request.FormId, id, request.Confirmed, ct);
        return status switch
        {
            FormOperationStatus.Success => NoContent(),
            FormOperationStatus.Forbidden => Forbid(),
            FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidErasure"),
            FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
            FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "storedSubmissionUnavailable"),
            _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
        };
    }

    [HttpGet("{root:guid}/deletion-history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<SubmissionErasureResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(Guid root, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default) =>
        Reply(await _erasure.HistoryAsync(root, page, pageSize, ct),
            value => new PageResponse<SubmissionErasureResponse>(value.Total,
                value.Items.Select(item => new SubmissionErasureResponse(item.Id, item.ActorKey, item.DeletedUtc)).ToArray()));

    private IActionResult Reply<T, TResponse>(FormResult<T> result, Func<T, TResponse> map) where T : class => result.Status switch
    {
        FormOperationStatus.Success when result.Value is not null => Ok(map(result.Value)),
        FormOperationStatus.Forbidden => Forbid(),
        FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
        FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidFilters"),
        FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "storedSubmissionUnavailable"),
        _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
    };

    private ObjectResult Error(int status, string code) =>
        StatusCode(status, new FormErrorResponse(code, []));
}


public sealed record EraseSubmissionRequest(Guid FormId, bool Confirmed);
public sealed record SubmissionErasureResponse(Guid Id, Guid ActorKey, DateTime DeletedUtc);
