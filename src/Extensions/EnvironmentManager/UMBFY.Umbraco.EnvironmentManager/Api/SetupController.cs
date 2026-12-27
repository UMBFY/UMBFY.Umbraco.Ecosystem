using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>ENV-12 Management API for guided setup progress.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/setup")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class SetupController : ManagementApiControllerBase
{
    private readonly ISetupStateService _setup;
    private readonly IEnvironmentReadinessService _readiness;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public SetupController(
        ISetupStateService setup,
        IEnvironmentReadinessService readiness,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _setup = setup;
        _readiness = readiness;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <summary>
    /// Readiness checks for this installation, each with the fix attached. Read-only.
    /// </summary>
    [HttpGet("readiness")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ReadinessReportResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Readiness(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        Domain.Onboarding.ReadinessReport report = await _readiness
            .RunAsync(cancellationToken)
            .ConfigureAwait(false);

        return Ok(new ReadinessReportResponseModel
        {
            IsReady = report.IsReady,
            Headline = report.Headline,
            WorstStatus = report.WorstStatus.ToString(),
            PassCount = report.PassCount,
            WarnCount = report.WarnCount,
            FailCount = report.FailCount,
            GeneratedUtc = report.GeneratedUtc,
            Checks = report.Checks
                .Select(c => new ReadinessCheckResponseModel
                {
                    Id = c.Id,
                    Category = c.Category,
                    Title = c.Title,
                    Status = c.Status.ToString(),
                    Detail = c.Detail,
                    FixHint = c.FixHint,
                    FixPath = c.FixPath,
                    DocsPath = c.DocsPath,
                    IsBlocking = c.IsBlocking,
                })
                .ToArray(),
        });
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SetupStateResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        SetupState state = await _setup.GetAsync(cancellationToken).ConfigureAwait(false);
        return Ok(DashboardMapper.Map(state));
    }

    [HttpPut]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SetupStateResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Save(
        [FromBody] SaveSetupStateRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        if (request?.CompletedSteps is null)
        {
            return BadRequest();
        }

        List<SetupStep> steps = [];
        foreach (string name in request.CompletedSteps)
        {
            if (!Enum.TryParse(name, ignoreCase: true, out SetupStep step))
            {
                return BadRequest(new { errorCode = "InvalidSetupStep", message = $"Unknown step '{name}'." });
            }

            steps.Add(step);
        }

        SetupState state = await _setup.SaveAsync(steps, cancellationToken).ConfigureAwait(false);
        return Ok(DashboardMapper.Map(state));
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
