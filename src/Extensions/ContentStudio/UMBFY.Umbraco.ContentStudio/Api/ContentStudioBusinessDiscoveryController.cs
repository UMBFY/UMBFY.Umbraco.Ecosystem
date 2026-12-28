using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/business-profiles")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
public sealed class ContentStudioBusinessDiscoveryController : ManagementApiControllerBase
{
    private readonly IBusinessDiscoveryService _discovery;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioBusinessDiscoveryController(
        IBusinessDiscoveryService discovery,
        IBackOfficeSecurityAccessor security)
    {
        _discovery = discovery ?? throw new ArgumentNullException(nameof(discovery));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("{profileId:guid}/discovery/scopes")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RunBusinessDiscovery)]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public IActionResult ListScopes(Guid profileId) =>
        Ok(_discovery.ListScopes());

    [HttpPost("{profileId:guid}/discovery/preflight")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RunBusinessDiscovery)]
    [ProducesResponseType(typeof(BusinessDiscoveryPreflightResult), StatusCodes.Status200OK)]
    public Task<IActionResult> Preflight(
        Guid profileId,
        [FromBody] BusinessDiscoveryPreflightRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.PreflightAsync(profileId, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{profileId:guid}/discovery/start")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RunBusinessDiscovery)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status201Created)]
    public Task<IActionResult> Start(
        Guid profileId,
        [FromBody] BusinessDiscoveryStartRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            GenerationJobView job = await _discovery
                .StartAsync(profileId, request, user, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(GetJob), new { profileId, jobId = job.Id }, job);
        });

    [HttpGet("{profileId:guid}/discovery/jobs/{jobId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RunBusinessDiscovery)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetJob(
        Guid profileId,
        Guid jobId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            GenerationJobView? job = await _discovery.GetJobAsync(profileId, jobId, user, cancellationToken)
                .ConfigureAwait(false);
            return job is null ? NotFound() : Ok(job);
        });

    [HttpPost("{profileId:guid}/discovery/jobs/{jobId:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.RunBusinessDiscovery)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    public Task<IActionResult> CancelJob(
        Guid profileId,
        Guid jobId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.CancelJobAsync(profileId, jobId, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{profileId:guid}/discovery/proposals")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)]
    [ProducesResponseType(typeof(BusinessDiscoveryProposalListView), StatusCodes.Status200OK)]
    public Task<IActionResult> ListProposals(
        Guid profileId,
        [FromQuery] string? state = null,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] bool? cultureScoped = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.ListProposalsAsync(
                    profileId, state, skip, take, user, cancellationToken, siteRootKey, culture, cultureScoped)
                .ConfigureAwait(false)));

    [HttpGet("{profileId:guid}/discovery/proposals/{id:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)]
    [ProducesResponseType(typeof(BusinessDiscoveryProposalView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetProposal(
        Guid profileId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            BusinessDiscoveryProposalView? proposal = await _discovery
                .GetProposalAsync(profileId, id, user, cancellationToken)
                .ConfigureAwait(false);
            return proposal is null ? NotFound() : Ok(proposal);
        });

    [HttpPost("{profileId:guid}/discovery/proposals/{id:guid}/decisions")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)]
    [ProducesResponseType(typeof(BusinessDiscoveryProposalView), StatusCodes.Status200OK)]
    public Task<IActionResult> ApplyDecisions(
        Guid profileId,
        Guid id,
        [FromBody] BusinessDiscoveryDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.ApplyDecisionsAsync(profileId, id, request, user, cancellationToken)
                .ConfigureAwait(false)));

    [HttpPost("{profileId:guid}/discovery/proposals/{id:guid}/apply")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)]
    [ProducesResponseType(typeof(BusinessDiscoveryProposalView), StatusCodes.Status200OK)]
    public Task<IActionResult> ApplyAccepted(
        Guid profileId,
        Guid id,
        [FromBody] BusinessDiscoveryApplyRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.ApplyAcceptedAsync(profileId, id, request, user, cancellationToken)
                .ConfigureAwait(false)));

    [HttpPost("{profileId:guid}/discovery/proposals/{id:guid}/reconcile")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewBusinessSuggestions)]
    [ProducesResponseType(typeof(BusinessDiscoveryProposalView), StatusCodes.Status200OK)]
    public Task<IActionResult> ReconcileApply(
        Guid profileId,
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _discovery.ReconcileApplyAsync(profileId, id, expectedRevision, user, cancellationToken)
                .ConfigureAwait(false)));

    private Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Task.FromResult<IActionResult>(Unauthorized());
        return action(user);
    }
}