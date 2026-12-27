using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-09 Management API for controlled promotion execution.
/// Clients may submit only PlanId (+ optional production confirmation) — never mutation steps.
/// Actor identity comes from authenticated back-office context only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class DeploymentsController : ManagementApiControllerBase
{
    private readonly IEnvironmentPromotionExecutionService _execution;
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IPromotionExecutionGate _executionGate;
    private readonly IEnvironmentManagerTargetEntitlements _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public DeploymentsController(
        IEnvironmentPromotionExecutionService execution,
        IEnvironmentPromotionPlanService plans,
        IPromotionExecutionGate executionGate,
        IEnvironmentManagerTargetEntitlements entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _execution = execution;
        _plans = plans;
        _executionGate = executionGate;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("plans/{planId:guid}/execute")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeploymentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Execute(
        Guid planId,
        [FromBody] ExecutePlanRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        string? actor = CurrentActor();
        if (actor is null || user is null)
        {
            return Unauthorized();
        }

        bool hasExecutePermission = user.Groups.Any(g =>
            g.Permissions?.Contains(IPromotionExecutionGate.ExecutePromotionPermission, StringComparer.OrdinalIgnoreCase) == true);
        if (!_executionGate.CanExecute(actor, isAuthenticated: true, hasExecutePermission, user.IsAdmin()))
        {
            return Forbid();
        }

        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return BadRequest(new { errorCode = "ExecutionDenied", message = $"Plan '{planId}' was not found." });
        }

        EntitlementDecision entitlement = await _entitlements
            .EvaluateAsync(EnvironmentManagerCapabilities.PromotionExecute, plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        IActionResult? entitlementDenied = EntitlementResponses.DenyIfNotAllowed(entitlement);
        if (entitlementDenied is not null)
        {
            return entitlementDenied;
        }

        // Never accept client-supplied mutation steps — request body may only acknowledge production intent.
        if (request?.Steps is { Count: > 0 })
        {
            return BadRequest(new { errorCode = "ClientStepsRejected", message = "Client-supplied mutation steps are not accepted." });
        }

        try
        {
            Deployment deployment = await _execution
                .ExecuteAsync(planId, actor, request?.ProductionConfirmed ?? false, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DeploymentMapper.Map(deployment));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ExecutionDenied", message = ex.Message });
        }
    }

    [HttpGet("deployments")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeploymentListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? sourceEnvironmentId = null,
        [FromQuery] Guid? targetEnvironmentId = null,
        [FromQuery] Guid? planId = null,
        [FromQuery] string? status = null,
        [FromQuery] bool? activeOnly = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        DeploymentStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse(status, true, out DeploymentStatus st))
        {
            parsed = st;
        }

        IReadOnlyList<Deployment> deployments = await _execution
            .ListAsync(sourceEnvironmentId, targetEnvironmentId, planId, parsed, activeOnly, skip, take, cancellationToken)
            .ConfigureAwait(false);
        int total = await _execution
            .CountAsync(sourceEnvironmentId, targetEnvironmentId, planId, parsed, activeOnly, cancellationToken)
            .ConfigureAwait(false);

        return Ok(new DeploymentListResponseModel
        {
            Items = deployments.Select(d => DeploymentMapper.Map(d, includeSteps: false)).ToArray(),
            Total = total,
            Skip = Math.Max(0, skip),
            Take = Math.Clamp(take, 1, 200),
        });
    }

    [HttpGet("deployments/{deploymentId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeploymentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        Deployment? deployment = await _execution.GetAsync(deploymentId, cancellationToken).ConfigureAwait(false);
        return deployment is null ? NotFound() : Ok(DeploymentMapper.Map(deployment));
    }

    [HttpGet("deployments/{deploymentId:guid}/steps")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<DeploymentStepResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetSteps(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<DeploymentStep> steps = await _execution.GetStepsAsync(deploymentId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(steps.Select(s => new DeploymentStepResponseModel
            {
                Id = s.Id,
                Sequence = s.Sequence,
                Operation = s.Operation.ToString(),
                Kind = s.Kind.ToString(),
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                Status = s.Status.ToString(),
                PlanStepFingerprint = s.PlanStepFingerprint,
                FailureCode = s.FailureCode == DeploymentFailureCode.None ? null : s.FailureCode.ToString(),
                FailureMessage = s.FailureMessage,
                Message = s.Result?.Message,
            }).ToArray());
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpGet("deployments/{deploymentId:guid}/events")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<DeploymentEventResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetEvents(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<DeploymentEvent> events = await _execution.GetEventsAsync(deploymentId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(events.Select(DeploymentMapper.Map).ToArray());
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpPost("deployments/{deploymentId:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeploymentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Cancel(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(_backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser, EnvironmentManagerPermissions.ExecutePromotion) is { } denied)
        {
            return denied;
        }

        string? actor = CurrentActor();
        if (actor is null)
        {
            return Unauthorized();
        }

        try
        {
            Deployment deployment = await _execution.CancelAsync(deploymentId, actor, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DeploymentMapper.Map(deployment));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    private string? CurrentActor()
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return null;
        }

        return string.IsNullOrWhiteSpace(user.Username) ? user.Name : user.Username;
    }
}
