using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-08 Management API for promotion plan approval governance.
/// Never executes plans or mutates Source/Target Umbraco state.
/// Actor identity is taken from authenticated back-office context only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class ApprovalsController : ManagementApiControllerBase
{
    private readonly IEnvironmentApprovalService _approvals;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ApprovalsController(
        IEnvironmentApprovalService approvals,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _approvals = approvals;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("plans/{planId:guid}/approval-requests")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RequestApproval(Guid planId, CancellationToken cancellationToken = default)
    {
        string? actor = CurrentActor();
        if (actor is null)
        {
            return Unauthorized();
        }

        try
        {
            ApprovalRequest request = await _approvals
                .RequestApprovalAsync(planId, actor, cancellationToken)
                .ConfigureAwait(false);
            return Ok(ApprovalMapper.Map(request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ApprovalRequestDenied", message = ex.Message });
        }
    }

    [HttpGet("plans/{planId:guid}/approval")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetPlanApproval(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        ApprovalRequest? request = await _approvals
            .RevalidateAndInvalidateIfNeededAsync(planId, cancellationToken)
            .ConfigureAwait(false);
        return request is null ? NotFound() : Ok(ApprovalMapper.Map(request));
    }

    [HttpGet("approval-requests/{requestId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetRequest(Guid requestId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        ApprovalRequest? request = await _approvals.GetRequestAsync(requestId, cancellationToken).ConfigureAwait(false);
        return request is null ? NotFound() : Ok(ApprovalMapper.Map(request));
    }

    [HttpGet("approval-requests/{requestId:guid}/history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<ApprovalEventResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetHistory(Guid requestId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<ApprovalEvent> events = await _approvals
                .GetHistoryAsync(requestId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(events.Select(e => new ApprovalEventResponseModel
            {
                Id = e.Id,
                Kind = e.Kind.ToString(),
                Actor = e.Actor,
                OccurredUtc = e.OccurredUtc,
                Reason = e.Reason,
                Metadata = e.Metadata,
            }).ToArray());
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpPost("approval-requests/{requestId:guid}/approve")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Approve(
        Guid requestId,
        [FromBody] ApproveRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(_backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser, EnvironmentManagerPermissions.ApprovePromotion) is { } denied)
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
            ApprovalRequest request = await _approvals
                .ApproveAsync(
                    requestId,
                    actor,
                    body?.Comment,
                    body?.DestructiveAcknowledged ?? false,
                    body?.CriticalRiskAcknowledged ?? false,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(ApprovalMapper.Map(request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ApprovalDenied", message = ex.Message });
        }
    }

    [HttpPost("approval-requests/{requestId:guid}/reject")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Reject(
        Guid requestId,
        [FromBody] RejectRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(_backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser, EnvironmentManagerPermissions.ApprovePromotion) is { } denied)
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
            ApprovalRequest request = await _approvals
                .RejectAsync(requestId, actor, body?.Reason ?? string.Empty, cancellationToken)
                .ConfigureAwait(false);
            return Ok(ApprovalMapper.Map(request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RejectionDenied", message = ex.Message });
        }
    }

    [HttpPost("approval-requests/{requestId:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApprovalRequestResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Cancel(
        Guid requestId,
        [FromBody] CancelRequestModel? body,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(_backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser, EnvironmentManagerPermissions.ExecutePromotion, EnvironmentManagerPermissions.ApprovePromotion) is { } denied)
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
            ApprovalRequest request = await _approvals
                .CancelAsync(requestId, actor, body?.Reason, cancellationToken)
                .ConfigureAwait(false);
            return Ok(ApprovalMapper.Map(request));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "CancelDenied", message = ex.Message });
        }
    }

    [HttpGet("plans/{planId:guid}/execution-eligibility")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ExecutionEligibilityResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetEligibility(Guid planId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            ExecutionEligibility eligibility = await _approvals
                .GetExecutionEligibilityAsync(planId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(ApprovalMapper.Map(eligibility));
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    private string? CurrentActor()
    {
        global::Umbraco.Cms.Core.Models.Membership.IUser? user =
            _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return null;
        }

        // Prefer username; never accept client-supplied approver identity.
        return string.IsNullOrWhiteSpace(user.Username) ? user.Name : user.Username;
    }
}
