using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.MediaOrder.Import;
using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.MediaOrder.Api;

/// <summary>Smart Folder Import. Files are uploaded first through Umbraco's temporary-file API.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/import")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessMedia)]
public sealed class ImportController : ManagementApiControllerBase
{
    private readonly IMediaImportService _imports;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ImportController(IMediaImportService imports, IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _imports = imports;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("plan")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportPlan), StatusCodes.Status200OK)]
    public Task<IActionResult> Plan([FromBody] MediaImportPlanRequest request, CancellationToken cancellationToken = default) =>
        Run(user => _imports.PlanAsync(user, request, cancellationToken));

    [HttpPost("start")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportPlan), StatusCodes.Status200OK)]
    public Task<IActionResult> Start([FromBody] MediaImportPlanRequest request, CancellationToken cancellationToken = default) =>
        Run(user => _imports.StartAsync(user, request, cancellationToken));

    [HttpPost("{operationKey:guid}/folders")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MediaImportItemResult>), StatusCodes.Status200OK)]
    public Task<IActionResult> Folders(Guid operationKey, CancellationToken cancellationToken = default) =>
        Run(user => _imports.CreateFoldersAsync(user, operationKey, cancellationToken));

    [HttpPost("{operationKey:guid}/files/{clientItemId}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportItemResult), StatusCodes.Status200OK)]
    public Task<IActionResult> File(
        Guid operationKey,
        string clientItemId,
        [FromBody] MediaImportFileRequest request,
        CancellationToken cancellationToken = default) =>
        Run(user => _imports.ImportFileAsync(user, operationKey, clientItemId, request.TemporaryFileId, cancellationToken));

    [HttpPost("{operationKey:guid}/complete")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportStatusResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Complete(
        Guid operationKey,
        [FromBody] MediaImportCompleteRequest? request,
        CancellationToken cancellationToken = default) =>
        Run(user => _imports.CompleteAsync(user, operationKey, request ?? new MediaImportCompleteRequest(), cancellationToken));

    [HttpPost("{operationKey:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportStatusResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Cancel(Guid operationKey, CancellationToken cancellationToken = default) =>
        Run(user => _imports.CancelAsync(user, operationKey, cancellationToken));

    [HttpGet("{operationKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportStatusResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Status(Guid operationKey, CancellationToken cancellationToken = default) =>
        Run(user => _imports.GetStatusAsync(user, operationKey, cancellationToken));

    [HttpGet("{operationKey:guid}/report")]
    [MapToApiVersion("1.0")]
    [Produces("text/csv")]
    public async Task<IActionResult> Report(Guid operationKey, CancellationToken cancellationToken = default)
    {
        IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            string csv = await _imports.GetReportCsvAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
            return new FileContentResult(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray(), "text/csv")
            {
                FileDownloadName = "media-folder-import-report.csv",
            };
        }
        catch (MediaImportException ex)
        {
            return ImportProblem(ex);
        }
    }

    [HttpPost("destination")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportDestinationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Destination([FromBody] MediaImportDestinationRequest request, CancellationToken cancellationToken = default) =>
        Run(user => _imports.ResolveFolderPathAsync(user, request.BaseKey, request.Segments ?? [], cancellationToken));

    /// <summary>The folder uploads go to for the current user: the preferred one, or one of their own when it is off limits.</summary>
    [HttpGet("destination")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaImportDefaultDestinationResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> DefaultDestination([FromQuery] Guid? preferredKey = null, CancellationToken cancellationToken = default) =>
        Run(user => _imports.GetDefaultDestinationAsync(user, preferredKey, cancellationToken));

    [HttpGet("history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MediaImportStatusResponse>), StatusCodes.Status200OK)]
    public Task<IActionResult> History([FromQuery] int take = 10, CancellationToken cancellationToken = default) =>
        Run(user => _imports.GetHistoryAsync(user, take, cancellationToken));

    private async Task<IActionResult> Run<T>(Func<IUser, Task<T>> action)
    {
        IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await action(user).ConfigureAwait(false));
        }
        catch (MediaImportException ex)
        {
            return ImportProblem(ex);
        }
    }

    private ObjectResult ImportProblem(MediaImportException ex)
    {
        var problem = new ProblemDetails
        {
            Status = ex.StatusCode,
            Title = ex.Message,
            Type = "umbfy-media-order-import",
        };
        problem.Extensions["code"] = ex.Code;
        return new ObjectResult(problem) { StatusCode = ex.StatusCode };
    }
}
