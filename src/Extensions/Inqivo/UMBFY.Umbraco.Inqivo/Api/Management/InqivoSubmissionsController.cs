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
