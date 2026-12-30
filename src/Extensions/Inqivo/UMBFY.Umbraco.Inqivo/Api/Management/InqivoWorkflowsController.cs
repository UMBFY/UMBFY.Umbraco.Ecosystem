using System.Text.Json;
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
public sealed class InqivoWorkflowsController(IServiceProvider services) : ManagementApiControllerBase
{
    private readonly WorkflowManagement _workflows = services.GetRequiredService<WorkflowManagement>();

    [HttpGet("{root:guid}/{formId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(WorkflowDesignerResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid root, Guid formId, CancellationToken ct) =>
        Reply(await _workflows.GetAsync(root, formId, ct), WorkflowManagementMapper.Designer);

    [HttpPost("{root:guid}/{formId:guid}/publish")]
    [MapToApiVersion("1.0")]
    [RequestSizeLimit(128 * 1024)]
    [ProducesResponseType(typeof(WorkflowVersionResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Publish(Guid root, Guid formId, [FromBody] JsonElement body, CancellationToken ct)
    {
        // Parse strictly rather than allowing MVC to silently drop unknown/duplicate properties.
        if (!WorkflowManagementMapper.TryParse(body, out var request, out var definition))
            return Error(StatusCodes.Status400BadRequest, "invalidWorkflow");
        return Reply(await _workflows.PublishAsync(root, formId, request!.FormVersionId, request.ExpectedWorkflowVersion, definition!, ct),
            WorkflowManagementMapper.Version);
    }

    private IActionResult Reply<T, TResponse>(FormResult<T> result, Func<T, TResponse> map) where T : class =>
        result.Status switch
        {
            FormOperationStatus.Success when result.Value is not null => Ok(map(result.Value)),
            FormOperationStatus.Forbidden => Forbid(),
            FormOperationStatus.NotFound => Error(StatusCodes.Status404NotFound, "notFound"),
            FormOperationStatus.Invalid => Error(StatusCodes.Status400BadRequest, "invalidWorkflow"),
            FormOperationStatus.Conflict => Error(StatusCodes.Status409Conflict, "workflowConflict"),
            FormOperationStatus.Archived => Error(StatusCodes.Status409Conflict, "archived"),
            FormOperationStatus.InvalidStoredDefinition => Error(StatusCodes.Status409Conflict, "storedDefinitionUnavailable"),
            _ => Error(StatusCodes.Status500InternalServerError, "unavailable"),
        };

    private ObjectResult Error(int status, string code) => StatusCode(status, new FormErrorResponse(code, []));
}
