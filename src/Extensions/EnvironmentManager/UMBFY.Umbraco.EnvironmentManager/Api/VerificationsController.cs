using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-10 Management API for post-promotion verification.
/// Clients submit only deploymentId — never expected state.
/// Read-only: no repair or rollback endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class VerificationsController : ManagementApiControllerBase
{
    private readonly IEnvironmentDeploymentVerificationService _verification;
    private readonly IPromotionVerificationGate _gate;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public VerificationsController(
        IEnvironmentDeploymentVerificationService verification,
        IPromotionVerificationGate gate,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _verification = verification;
        _gate = gate;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("deployments/{deploymentId:guid}/verify")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(VerificationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Verify(Guid deploymentId, CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        string? actor = CurrentActor();
        if (actor is null || user is null)
        {
            return Unauthorized();
        }

        bool hasPermission = user.Groups.Any(g =>
            g.Permissions?.Contains(IPromotionVerificationGate.VerifyPromotionPermission, StringComparer.OrdinalIgnoreCase) == true);
        if (!_gate.CanVerify(actor, isAuthenticated: true, hasPermission, user.IsAdmin()))
        {
            return Forbid();
        }

        try
        {
            DeploymentVerification result = await _verification
                .VerifyAsync(deploymentId, actor, cancellationToken)
                .ConfigureAwait(false);
            return Ok(VerificationMapper.Map(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "VerificationDenied", message = ex.Message });
        }
    }

    [HttpGet("deployments/{deploymentId:guid}/verifications")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<VerificationResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListForDeployment(
        Guid deploymentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<DeploymentVerification> items = await _verification
            .ListForDeploymentAsync(deploymentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(items.Select(v => VerificationMapper.Map(v, includeDetails: false)).ToArray());
    }

    [HttpGet("verifications/{verificationId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(VerificationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid verificationId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        DeploymentVerification? v = await _verification.GetAsync(verificationId, cancellationToken).ConfigureAwait(false);
        return v is null ? NotFound() : Ok(VerificationMapper.Map(v));
    }

    [HttpGet("verifications/{verificationId:guid}/steps")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<StepVerificationResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSteps(Guid verificationId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<StepVerification> steps = await _verification
                .GetStepsAsync(verificationId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(steps.Select(s => new StepVerificationResponseModel
            {
                DeploymentStepId = s.DeploymentStepId,
                PlanStepId = s.PlanStepId,
                Sequence = s.Sequence,
                Operation = s.Operation.ToString(),
                Kind = s.Kind.ToString(),
                Identity = s.Identity,
                DisplayName = s.DisplayName,
                ExpectedState = s.ExpectedState,
                ObservedState = s.ObservedState,
                Status = s.Status.ToString(),
                Differences = s.Differences,
                Evidence = s.Evidence,
            }).ToArray());
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    [HttpGet("verifications/{verificationId:guid}/findings")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<VerificationFindingResponseModel>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFindings(Guid verificationId, CancellationToken cancellationToken = default)
    {
        if (CurrentActor() is null)
        {
            return Unauthorized();
        }

        try
        {
            IReadOnlyList<VerificationFinding> findings = await _verification
                .GetFindingsAsync(verificationId, cancellationToken)
                .ConfigureAwait(false);
            return Ok(findings.Select(f => new VerificationFindingResponseModel
            {
                Code = f.Code,
                Severity = f.Severity.ToString(),
                Kind = f.Kind?.ToString(),
                Identity = f.Identity,
                Expected = f.Expected,
                Observed = f.Observed,
                FieldPath = f.FieldPath,
                Message = f.Message,
            }).ToArray());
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
