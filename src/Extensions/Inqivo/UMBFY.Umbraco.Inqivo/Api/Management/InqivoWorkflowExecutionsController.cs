using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Workflows;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api.Management;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/workflows")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InqivoWorkflowExecutionsController(IServiceProvider services) : ManagementApiControllerBase
{
    private readonly WorkflowDiagnostics _diagnostics = services.GetRequiredService<WorkflowDiagnostics>();

    [HttpGet("{root:guid}/{formId:guid}/executions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PageResponse<WorkflowExecutionResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid root, Guid formId, [FromQuery] int page = 1, [FromQuery] int pageSize = 25,
        [FromQuery] string? state = null, [FromQuery] Guid? executionId = null, [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? before = null, CancellationToken ct = default) =>
        Reply(await _diagnostics.ListAsync(root, formId, new(page, pageSize, WorkflowExecutionMapper.ParseState(state), executionId, from, before), ct),
            rows => new PageResponse<WorkflowExecutionResponse>(rows.Total, rows.Items.Select(WorkflowExecutionMapper.Summary).ToArray()));

    [HttpGet("{root:guid}/{formId:guid}/executions/{executionId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(WorkflowExecutionDetailResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Detail(Guid root, Guid formId, Guid executionId, CancellationToken ct) =>
        Reply(await _diagnostics.DetailAsync(root, formId, executionId, ct), WorkflowExecutionMapper.Detail);

    private IActionResult Reply<T, TResponse>(FormResult<T> result, Func<T, TResponse> map) where T : class =>
        result.Status switch
        {
            FormOperationStatus.Success when result.Value is not null => Ok(map(result.Value)),
            FormOperationStatus.Forbidden => Forbid(),
            FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
            FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidExecutionQuery"),
            FormOperationStatus.Conflict or FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "executionUnavailable"),
            _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
        };

    private ObjectResult Error(int status, string code) => StatusCode(status, new FormErrorResponse(code, []));
}
