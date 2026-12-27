using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-11 Management API for recovery assessment, planning, approval, and execution.
/// Clients may submit only ids and acknowledgements — never recovery steps.
/// Actor identity comes from authenticated back-office context only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class RecoveryController : ManagementApiControllerBase
{
    private readonly IEnvironmentRecoveryService _recovery;
    private readonly IPromotionRecoveryGate _gate;
    private readonly IEnvironmentManagerTargetEntitlements _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public RecoveryController(
        IEnvironmentRecoveryService recovery,
        IPromotionRecoveryGate gate,
        IEnvironmentManagerTargetEntitlements entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _recovery = recovery;
        _gate = gate;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("deployments/{deploymentId:guid}/recovery/assess")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryAssessmentResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Assess(
        Guid deploymentId,
        [FromBody] AssessRecoveryRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        try
        {
            RecoveryMode mode = ParseMode(body?.Mode);
            RecoveryAssessment result = await _recovery
                .AssessAsync(deploymentId, actor!, mode, body?.SelectedKeys, cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpGet("deployments/{deploymentId:guid}/recovery/assessments")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<RecoveryAssessmentResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListAssessments(
        Guid deploymentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<RecoveryAssessment> items = await _recovery
            .ListAssessmentsAsync(deploymentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(items.Select(a => RecoveryMapper.Map(a, includeDetails: false)).ToArray());
    }

    [HttpPost("recovery/assessments/{assessmentId:guid}/plans")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryPlanResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> CreatePlan(
        Guid assessmentId,
        [FromBody] CreateRecoveryPlanRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        try
        {
            RecoveryMode mode = ParseMode(body?.Mode);
            RecoveryPlan plan = await _recovery
                .CreatePlanAsync(assessmentId, actor!, mode, body?.SelectedKeys, cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(plan));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpGet("recovery/plans/{planId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryPlanResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlan(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        RecoveryPlan? plan = await _recovery.GetPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        return plan is null ? NotFound() : Ok(RecoveryMapper.Map(plan));
    }

    [HttpPost("recovery/plans/{planId:guid}/approval-requests")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryApprovalResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> RequestApproval(Guid planId, CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        try
        {
            RecoveryApproval approval = await _recovery
                .RequestApprovalAsync(planId, actor!, cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(approval));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpPost("recovery/approvals/{approvalId:guid}/approve")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryApprovalResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Approve(
        Guid approvalId,
        [FromBody] ApproveRecoveryRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        try
        {
            RecoveryApproval approval = await _recovery
                .ApproveAsync(
                    approvalId,
                    actor!,
                    body?.Comment,
                    body?.DestructiveAcknowledged ?? false,
                    body?.CriticalAcknowledged ?? false,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(approval));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpPost("recovery/approvals/{approvalId:guid}/reject")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryApprovalResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Reject(
        Guid approvalId,
        [FromBody] RejectRecoveryRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        try
        {
            RecoveryApproval approval = await _recovery
                .RejectAsync(approvalId, actor!, body?.Comment, cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(approval));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpPost("recovery/plans/{planId:guid}/execute")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryExecutionResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Execute(
        Guid planId,
        [FromBody] ExecuteRecoveryRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        IActionResult? denied = EnsureCanRecover(out string? actor);
        if (denied is not null)
        {
            return denied;
        }

        RecoveryPlan? plan = await _recovery.GetPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = $"Recovery plan '{planId}' was not found." });
        }

        EntitlementDecision entitlement = await _entitlements
            .EvaluateAsync(EnvironmentManagerCapabilities.RecoveryExecute, plan.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        IActionResult? entitlementDenied = EntitlementResponses.DenyIfNotAllowed(entitlement);
        if (entitlementDenied is not null)
        {
            return entitlementDenied;
        }

        if (body?.Steps is { Count: > 0 })
        {
            return BadRequest(new { errorCode = "ClientStepsRejected", message = "Client-supplied recovery steps are not accepted." });
        }

        try
        {
            RecoveryExecution execution = await _recovery
                .ExecuteAsync(planId, actor!, body?.ProductionConfirmed ?? false, cancellationToken)
                .ConfigureAwait(false);
            return Ok(RecoveryMapper.Map(execution));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RecoveryDenied", message = ex.Message });
        }
    }

    [HttpGet("recovery/executions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<RecoveryExecutionResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListExecutions(
        [FromQuery] Guid? deploymentId = null,
        [FromQuery] Guid? recoveryPlanId = null,
        [FromQuery] Guid? targetEnvironmentId = null,
        [FromQuery] string? status = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        RecoveryExecutionStatus? parsed = null;
        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse(status, true, out RecoveryExecutionStatus st))
        {
            parsed = st;
        }

        IReadOnlyList<RecoveryExecution> items = await _recovery
            .ListExecutionsAsync(deploymentId, recoveryPlanId, targetEnvironmentId, parsed, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(items.Select(e => RecoveryMapper.Map(e, includeSteps: false)).ToArray());
    }

    [HttpGet("recovery/executions/{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryExecutionResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExecution(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        RecoveryExecution? execution = await _recovery.GetExecutionAsync(id, cancellationToken).ConfigureAwait(false);
        return execution is null ? NotFound() : Ok(RecoveryMapper.Map(execution));
    }

    [HttpGet("recovery/executions/{id:guid}/steps")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<RecoveryExecutionStepResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExecutionSteps(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        RecoveryExecution? execution = await _recovery.GetExecutionAsync(id, cancellationToken).ConfigureAwait(false);
        if (execution is null)
        {
            return NotFound();
        }

        return Ok(execution.Steps.Select(s => new RecoveryExecutionStepResponseModel
        {
            Id = s.Id,
            Sequence = s.Sequence,
            Operation = s.Operation.ToString(),
            Kind = s.Kind.ToString(),
            Identity = s.Identity,
            DisplayName = s.DisplayName,
            Status = s.Status.ToString(),
            PlanStepFingerprint = s.PlanStepFingerprint,
            FailureMessage = s.FailureMessage,
            Message = s.Result?.Message,
        }).ToArray());
    }

    [HttpGet("recovery/executions/{id:guid}/verifications")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RecoveryVerificationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetExecutionVerification(Guid id, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        RecoveryVerification? verification = await _recovery
            .GetExecutionVerificationAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return verification is null ? NotFound() : Ok(RecoveryMapper.Map(verification));
    }

    private IActionResult? EnsureCanRecover(out string? actor)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        actor = CurrentActor();
        if (actor is null || user is null)
        {
            return Unauthorized();
        }

        bool hasPermission = user.Groups.Any(g =>
            g.Permissions?.Contains(IPromotionRecoveryGate.RecoverPromotionPermission, StringComparer.OrdinalIgnoreCase) == true);
        if (!_gate.CanRecover(actor, isAuthenticated: true, hasPermission, user.IsAdmin()))
        {
            actor = null;
            return Forbid();
        }

        return null;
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

    private static RecoveryMode ParseMode(string? mode)
    {
        if (!string.IsNullOrWhiteSpace(mode) && Enum.TryParse(mode, true, out RecoveryMode parsed))
        {
            return parsed;
        }

        return RecoveryMode.FullManagedState;
    }
}
