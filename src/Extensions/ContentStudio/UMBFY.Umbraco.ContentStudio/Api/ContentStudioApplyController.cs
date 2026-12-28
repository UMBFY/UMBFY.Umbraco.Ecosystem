using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Apply;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Apply / revert Management API (M3.6). Class-level <see cref="ContentStudioAuthorizationPolicies.ViewProposals"/>;
/// apply/revert verbs add dedicated policies. Draft-only; no publish.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/apply")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
public sealed class ContentStudioApplyController : ManagementApiControllerBase
{
    private readonly IProposalApplyService _apply;
    private readonly IProposalRevertService _revert;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioApplyController(
        IProposalApplyService apply,
        IProposalRevertService revert,
        IBackOfficeSecurityAccessor security)
    {
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _revert = revert ?? throw new ArgumentNullException(nameof(revert));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApplyHistoryView), StatusCodes.Status200OK)]
    public async Task<IActionResult> History(
        [FromQuery] Guid? contentKey = null,
        [FromQuery] Guid? proposalId = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        ApplyHistoryView history = await _apply
            .ListHistoryAsync(user, contentKey, proposalId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(history);
    }

    [HttpGet("{applyId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ApplyOutcomeView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid applyId, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        ApplyOutcomeView? outcome = await _apply.GetOutcomeAsync(applyId, user, cancellationToken).ConfigureAwait(false);
        return outcome is null ? NotFound() : Ok(outcome);
    }

    [HttpPost("proposals/{proposalId:guid}/preflight")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ApplyProposals)]
    [ProducesResponseType(typeof(ApplyPreflightView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ApplyPreflight(
        Guid proposalId,
        [FromBody] ApplyRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _apply.PreflightAsync(proposalId, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("proposals/{proposalId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ApplyProposals)]
    [ProducesResponseType(typeof(ApplyOutcomeView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Apply(
        Guid proposalId,
        [FromBody] ApplyRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _apply.ApplyAsync(
                    proposalId,
                    request.ExpectedRevision,
                    request.IdempotencyKey,
                    user,
                    cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    /// <summary>
    /// Completes package bookkeeping when draft already matches applied values after BookkeepingIncomplete.
    /// Does not write content.
    /// </summary>
    [HttpPost("{applyId:guid}/reconcile-bookkeeping")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ApplyProposals)]
    [ProducesResponseType(typeof(ApplyOutcomeView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ReconcileBookkeeping(
        Guid applyId,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _apply.ReconcileApplyBookkeepingAsync(applyId, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpGet("{applyId:guid}/revert/availability")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(RevertAvailabilityView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevertAvailability(Guid applyId, CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _revert.GetAvailabilityAsync(applyId, user, cancellationToken).ConfigureAwait(false)))
            .ConfigureAwait(false);

    [HttpPost("{applyId:guid}/revert/preflight")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RevertProposals)]
    [ProducesResponseType(typeof(RevertPreflightView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public async Task<IActionResult> RevertPreflight(Guid applyId, CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _revert.PreflightAsync(applyId, user, cancellationToken).ConfigureAwait(false)))
            .ConfigureAwait(false);

    [HttpPost("{applyId:guid}/revert")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RevertProposals)]
    [ProducesResponseType(typeof(ApplyOutcomeView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status410Gone)]
    public async Task<IActionResult> Revert(
        Guid applyId,
        [FromBody] RevertRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _revert.RevertAsync(applyId, request.IdempotencyKey, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    private async Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (ApplyNotFoundException)
        {
            return NotFound();
        }
        catch (ApplyForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (ApplyRetentionExpiredException ex)
        {
            return StatusCode(StatusCodes.Status410Gone, ex.Message);
        }
        catch (ApplyConflictException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ApplyStaleException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ApplyValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ApplyServiceException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
