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
/// Read-only proposal Management API (M3.4). Reuses <see cref="ContentStudioAuthorizationPolicies.ViewProposals"/>
/// (Content section). Native Browse on the site/document is enforced in the service. No apply/decide endpoints.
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
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        ProposalListView list = await _proposals
            .ListAuthorizedAsync(user, siteRootKey, contentKey, state, skip, take, cancellationToken)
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

        ProposalView? proposal = await _proposals.GetAuthorizedAsync(id, user, cancellationToken).ConfigureAwait(false);
        return proposal is null ? NotFound() : Ok(proposal);
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
