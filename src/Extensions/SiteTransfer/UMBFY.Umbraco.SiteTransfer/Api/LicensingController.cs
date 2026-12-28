using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.SiteTransfer.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(SiteTransferConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Site Transfer")]
public sealed class LicensingController : ManagementApiControllerBase
{
    private readonly ISiteTransferLicenseService _licenses;
    private readonly IUmbfyEntitlementService _entitlements;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public LicensingController(
        ISiteTransferLicenseService licenses,
        IUmbfyEntitlementService entitlements,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _licenses = licenses;
        _entitlements = entitlements;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("licensing/status")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SiteTransferLicenseStatus), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        return Ok(await _licenses.GetStatusAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("licensing/activate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(LicenseActivationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Activate(
        [FromBody] ActivateLicenseRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!user.IsAdmin())
        {
            return StatusCode(StatusCodes.Status403Forbidden, new
            {
                title = "Administrator required",
                detail = "Only backoffice administrators may activate commercial licenses.",
            });
        }

        if (string.IsNullOrWhiteSpace(request?.EnvelopeJson))
        {
            return BadRequest(new { title = "Envelope required" });
        }

        LicenseActivationResult result = await _licenses
            .ActivateAsync(request.EnvelopeJson, user.Username ?? user.Key.ToString("D"), cancellationToken)
            .ConfigureAwait(false);
        return result.Succeeded ? Ok(result) : BadRequest(result);
    }

    [HttpPost("licensing/clear")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Clear(CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!user.IsAdmin())
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        await _licenses.ClearAsync(user.Username ?? user.Key.ToString("D"), cancellationToken).ConfigureAwait(false);
        return NoContent();
    }

    [HttpGet("licensing/entitlements/{capability}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EntitlementDecision), StatusCodes.Status200OK)]
    public async Task<IActionResult> EvaluateCapability(
        string capability,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        EntitlementDecision decision = await _entitlements
            .EvaluateAsync(SiteTransferConstants.PackageId, capability, cancellationToken)
            .ConfigureAwait(false);
        return Ok(decision);
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}

public sealed class ActivateLicenseRequest
{
    public string? EnvelopeJson { get; set; }
}
