using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.SiteTransfer.Api.Models;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Approval;
using UMBFY.Umbraco.SiteTransfer.Domain.Comparison;
using UMBFY.Umbraco.SiteTransfer.Domain.Deploy;
using UMBFY.Umbraco.SiteTransfer.Domain.Planning;
using UMBFY.Umbraco.SiteTransfer.Domain.Snapshots;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using UMBFY.Umbraco.SiteTransfer.Security;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.SiteTransfer.Api;

/// <summary>The deploy screen: preview, deploy, and what waits for approval.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(SiteTransferConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Site Transfer")]
public sealed class DeployController : ManagementApiControllerBase
{
    private readonly IEnvironmentDeployService _deploy;
    private readonly IEnvironmentComparisonService _comparisons;
    private readonly IEnvironmentApprovalService _approvals;
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly ISiteTransferTargetEntitlements _entitlements;
    private readonly ContentScopeAccess _contentAccess;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public DeployController(
        IEnvironmentDeployService deploy,
        IEnvironmentComparisonService comparisons,
        IEnvironmentApprovalService approvals,
        IEnvironmentPromotionPlanService plans,
        ISiteTransferTargetEntitlements entitlements,
        ContentScopeAccess contentAccess,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _deploy = deploy;
        _comparisons = comparisons;
        _approvals = approvals;
        _plans = plans;
        _entitlements = entitlements;
        _contentAccess = contentAccess;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <summary>
    /// Compares two environments as they are now. Changes nothing, so any backoffice user may look at the schema. Content
    /// takes the permission to deploy and access to the picked items.
    /// </summary>
    [HttpPost("deploy/preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeployPreviewResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Preview(
        [FromBody] DeployPreviewRequestModel request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        ContentScope? content = DeployMapper.Map(request.Content);
        if (content is not null && (PermissionResults.DenyUnless(user, SiteTransferPermissions.ExecutePromotion)
                ?? DenyContentUnless(_contentAccess.Allows(user, content))) is { } denied)
        {
            return denied;
        }

        DeployPreview preview = await _deploy
            .PreviewAsync(request.SourceEnvironmentId, request.TargetEnvironmentId, ActorFor(user), content, cancellationToken)
            .ConfigureAwait(false);
        return Ok(DeployMapper.Map(preview));
    }

    [HttpPost("deploy")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeployOutcomeResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Deploy(
        [FromBody] DeployRequestModel request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (PermissionResults.DenyUnless(user, SiteTransferPermissions.ExecutePromotion) is { } denied)
        {
            return denied;
        }

        EnvironmentComparison? comparison = await _comparisons
            .GetAsync(request.ComparisonId, cancellationToken)
            .ConfigureAwait(false);
        if (comparison is not null
            && await DenyByLicenceAsync(comparison.TargetEnvironmentId, cancellationToken).ConfigureAwait(false) is { } unlicensed)
        {
            return unlicensed;
        }

        if (comparison is not null)
        {
            HashSet<string> picked = (request.DifferenceKeys ?? []).ToHashSet(StringComparer.Ordinal);
            if (DenyContentUnless(_contentAccess.Allows(user!, comparison.Differences.Where(d => picked.Contains(d.StableKey))))
                is { } outOfReach)
            {
                return outOfReach;
            }
        }

        return await RunAsync(() => _deploy.DeployAsync(
                new DeployRequest(request.ComparisonId, request.DifferenceKeys ?? [], request.Confirmed),
                ActorFor(user!),
                cancellationToken))
            .ConfigureAwait(false);
    }

    /// <summary>Deploys what was approved.</summary>
    [HttpPost("deploy/approved/{approvalRequestId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DeployOutcomeResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> DeployApproved(Guid approvalRequestId, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (PermissionResults.DenyUnless(user, SiteTransferPermissions.ExecutePromotion) is { } denied)
        {
            return denied;
        }

        ApprovalRequest? approval = await _approvals.GetRequestAsync(approvalRequestId, cancellationToken).ConfigureAwait(false);
        PromotionPlan? plan = approval is null
            ? null
            : await _plans.GetAsync(approval.PlanId, cancellationToken).ConfigureAwait(false);
        EnvironmentComparison? comparison = plan is null
            ? null
            : await _comparisons.GetAsync(plan.ComparisonId, cancellationToken).ConfigureAwait(false);
        if (comparison is not null)
        {
            HashSet<string> planned = plan!.Steps.Select(s => s.DifferenceStableKey).ToHashSet(StringComparer.Ordinal);
            if (DenyContentUnless(_contentAccess.Allows(user!, comparison.Differences.Where(d => planned.Contains(d.StableKey))))
                is { } outOfReach)
            {
                return outOfReach;
            }
        }

        if (plan is not null
            && await DenyByLicenceAsync(plan.TargetEnvironmentId, cancellationToken).ConfigureAwait(false) is { } unlicensed)
        {
            return unlicensed;
        }

        return await RunAsync(() => _deploy.RunApprovedAsync(approvalRequestId, ActorFor(user!), cancellationToken))
            .ConfigureAwait(false);
    }

    [HttpGet("deploy/pending")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<PendingDeploymentResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Pending(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<PendingDeployment> pending = await _deploy.ListPendingAsync(cancellationToken).ConfigureAwait(false);
        return Ok(pending.Select(DeployMapper.Map).ToArray());
    }

    private async Task<IActionResult> RunAsync(Func<Task<DeployOutcome>> deploy)
    {
        try
        {
            return Ok(DeployMapper.Map(await deploy().ConfigureAwait(false)));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DeployDenied", message = ex.Message });
        }
    }

    private static IActionResult? DenyContentUnless(bool allowed) => allowed ? null : PermissionResults.ContentOutOfReach();

    private async Task<IActionResult?> DenyByLicenceAsync(Guid targetEnvironmentId, CancellationToken cancellationToken)
    {
        EntitlementDecision entitlement = await _entitlements
            .EvaluateAsync(SiteTransferCapabilities.PromotionExecute, targetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        return EntitlementResponses.DenyIfNotAllowed(entitlement);
    }

    // Same name as the approvals and deployments endpoints use: "may not approve your own" compares these names.
    private static DeployActor ActorFor(IUser user) => new(
        string.IsNullOrWhiteSpace(user.Username) ? user.Name ?? "backoffice" : user.Username,
        SiteTransferPermissions.Has(user, SiteTransferPermissions.ApprovePromotion));

    private IUser? CurrentUser() => _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
