using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-12 fresh bootstrap preview and plan generation.
/// Plans reuse ENV-07 comparison + PromotionPlanEngine; clients then approve/execute/verify as usual.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/bootstrap")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class BootstrapController : ManagementApiControllerBase
{
    private readonly IEnvironmentBootstrapService _bootstrap;
    private readonly IEnvironmentManagerTargetEntitlements _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public BootstrapController(
        IEnvironmentBootstrapService bootstrap,
        IEnvironmentManagerTargetEntitlements entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _bootstrap = bootstrap;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BootstrapPreviewResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Preview(
        [FromBody] BootstrapPairRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (request is null)
        {
            return BadRequest();
        }

        try
        {
            BootstrapPreview preview = await _bootstrap
                .PreviewAsync(
                    request.SourceEnvironmentId,
                    request.TargetEnvironmentId,
                    user.Name ?? user.Username ?? "backoffice",
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(DashboardMapper.Map(preview));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "BootstrapRejected", message = ex.Message });
        }
    }

    [HttpPost("plan")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PromotionPlanResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Plan(
        [FromBody] BootstrapPairRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (request is null)
        {
            return BadRequest();
        }

        EntitlementDecision entitlement = await _entitlements
            .EvaluateAsync(EnvironmentManagerCapabilities.BootstrapExecute, request.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        IActionResult? entitlementDenied = EntitlementResponses.DenyIfNotAllowed(entitlement);
        if (entitlementDenied is not null)
        {
            return entitlementDenied;
        }

        try
        {
            PromotionPlan plan = await _bootstrap
                .GenerateBootstrapPlanAsync(
                    request.SourceEnvironmentId,
                    request.TargetEnvironmentId,
                    user.Name ?? user.Username ?? "backoffice",
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(PlanMapper.Map(plan));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "BootstrapRejected", message = ex.Message });
        }
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
