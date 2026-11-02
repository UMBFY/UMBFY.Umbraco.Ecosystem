using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-07 Management API for read-only promotion planning and preflight.
/// Never executes, approves, or mutates Source/Target Umbraco state.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class PlansController : ManagementApiControllerBase
{
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public PlansController(
        IEnvironmentPromotionPlanService plans,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _plans = plans;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("comparisons/{comparisonId:guid}/plans")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PromotionPlanResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        Guid comparisonId,
        [FromBody] CreatePlanRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            PlanSelection selection = PlanMapper.ToSelection(request?.Selection);
            string? actor = CurrentUser()?.Username;
            PromotionPlan plan = await _plans
                .CreateAsync(comparisonId, selection, request?.ImpactAnalysisId, actor, persist: true, cancellationToken)
                .ConfigureAwait(false);
            return Ok(PlanMapper.Map(plan));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { errorCode = "PlanRejected", message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "PlanRejected", message = ex.Message });
        }
    }

    [HttpGet("plans")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<PromotionPlanResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? sourceEnvironmentId = null,
        [FromQuery] Guid? targetEnvironmentId = null,
        [FromQuery] Guid? comparisonId = null,
        [FromQuery] PlanStatus? status = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<PromotionPlan> plans = await _plans
            .ListAsync(sourceEnvironmentId, targetEnvironmentId, comparisonId, status, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(plans.Select(p => PlanMapper.Map(p, includeSteps: false)).ToArray());
    }

    [HttpGet("plans/{planId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PromotionPlanResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false);
        return plan is null ? NotFound() : Ok(PlanMapper.Map(plan));
    }

    [HttpGet("plans/{planId:guid}/steps")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<PlanStepResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSteps(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false);
        return plan is null ? NotFound() : Ok(PlanMapper.Map(plan).Steps);
    }

    [HttpPost("plans/{planId:guid}/validate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PlanFreshnessResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Validate(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(planId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(PlanMapper.Map(freshness));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpPost("plans/{planId:guid}/preflight")]
    [HttpGet("plans/{planId:guid}/preflight")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PreflightResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Preflight(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            PreflightResult result = await _plans.RunPreflightAsync(planId, cancellationToken).ConfigureAwait(false);
            return Ok(PlanMapper.Map(result));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
