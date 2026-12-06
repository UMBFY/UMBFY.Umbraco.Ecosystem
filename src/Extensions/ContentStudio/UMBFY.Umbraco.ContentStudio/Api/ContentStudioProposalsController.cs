using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Proposals;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Proposal Management API (M3.5). Class-level <see cref="ContentStudioAuthorizationPolicies.ViewProposals"/>;
/// decision actions add <see cref="ContentStudioAuthorizationPolicies.ReviewProposals"/>. Native Browse/Update
/// enforced in the service. No apply/publish endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/proposals")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
public sealed class ContentStudioProposalsController : ManagementApiControllerBase
{
    private readonly IProposalService _proposals;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioProposalsController(
        IProposalService proposals,
        IBackOfficeSecurityAccessor security)
    {
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProposalListView), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] Guid? contentKey = null,
        [FromQuery] string? state = null,
        [FromQuery] string? culture = null,
        [FromQuery] bool? cultureScoped = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        ProposalListView list = await _proposals
            .ListAuthorizedAsync(user, siteRootKey, contentKey, state, skip, take, cancellationToken, culture, cultureScoped)
            .ConfigureAwait(false);
        return Ok(list);
    }

    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            ProposalView? proposal = await _proposals.GetAuthorizedAsync(id, user, cancellationToken).ConfigureAwait(false);
            return proposal is null ? NotFound() : Ok(proposal);
        }
        catch (ProposalReadForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
    }

    [HttpPost("{id:guid}/items/{itemId:guid}/accept")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AcceptItem(
        Guid id,
        Guid itemId,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _proposals.AcceptItemAsync(id, itemId, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("{id:guid}/items/{itemId:guid}/reject")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectItem(
        Guid id,
        Guid itemId,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _proposals.RejectItemAsync(id, itemId, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("{id:guid}/items/{itemId:guid}/clear")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ClearItem(
        Guid id,
        Guid itemId,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _proposals.ClearItemDecisionAsync(id, itemId, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("{id:guid}/accept-all")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AcceptAll(
        Guid id,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _proposals.AcceptAllEligibleAsync(id, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("{id:guid}/reject")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> RejectProposal(
        Guid id,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        await Execute(async user =>
            Ok(await _proposals.RejectProposalAsync(id, request.ExpectedRevision, user, cancellationToken)
                .ConfigureAwait(false))).ConfigureAwait(false);

    [HttpPost("{id:guid}/refresh-stale")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(ProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RefreshStale(Guid id, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        ProposalView? proposal = await _proposals.RefreshStaleStateAsync(id, user, cancellationToken).ConfigureAwait(false);
        return proposal is null ? NotFound() : Ok(proposal);
    }

    private async Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (ProposalNotFoundException)
        {
            return NotFound();
        }
        catch (ProposalConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ProposalStaleException ex)
        {
            return Conflict(ex.Message);
        }
        catch (ProposalDecisionForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (ProposalValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ProposalServiceException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
