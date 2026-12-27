using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// One-paste environment pairing. Both endpoints require an administrator: issuing a code hands out
/// an inbound credential, and redeeming one registers a peer this site will talk to.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/pairing")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class PairingController : ManagementApiControllerBase
{
    private readonly IEnvironmentPairingService _pairing;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public PairingController(
        IEnvironmentPairingService pairing,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _pairing = pairing;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <summary>Issues a pairing code for this environment. Run this on the site that will be read.</summary>
    [HttpPost("code")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PairingCodeResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Issue(
        [FromBody] IssuePairingCodeRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!user.IsAdmin())
        {
            return Forbid("AdministratorRequired", "Issuing a pairing code requires a backoffice administrator.");
        }

        Uri? baseUrl = ResolveBaseUrl(request?.BaseUrl, out string? baseUrlError);
        if (baseUrl is null)
        {
            return BadRequest(new { errorCode = "InvalidBaseUrl", message = baseUrlError });
        }

        TimeSpan? lifetime = request?.LifetimeMinutes is { } minutes and > 0
            ? TimeSpan.FromMinutes(Math.Min(minutes, 1440))
            : null;

        PairingIssueResult result;
        try
        {
            result = await _pairing
                .IssueAsync(
                    new PairingIssueRequest(baseUrl, lifetime, request?.AllowDeployments ?? false),
                    user.Name ?? user.Username ?? "backoffice",
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "PairingCodeRejected", message = ex.Message });
        }

        return Ok(new PairingCodeResponseModel
        {
            Code = result.Code,
            Identity = result.Identity,
            EnvironmentType = result.EnvironmentType,
            BaseUrl = result.BaseUrl.ToString(),
            ExpiresUtc = result.ExpiresUtc,
            CredentialReference = result.CredentialReference,
            Warnings = result.Warnings,
        });
    }

    /// <summary>Redeems a pairing code. Run this on the managing site.</summary>
    [HttpPost("redeem")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PairingRedeemResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Redeem(
        [FromBody] RedeemPairingCodeRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (!user.IsAdmin())
        {
            return Forbid("AdministratorRequired", "Redeeming a pairing code requires a backoffice administrator.");
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Code))
        {
            return BadRequest(new
            {
                errorCode = "PairingCodeMissing",
                message = "Paste the pairing code generated on the other environment.",
            });
        }

        PairingRedeemResult result = await _pairing
            .RedeemAsync(
                new PairingRedeemRequest(
                    request.Code,
                    request.Name,
                    request.CreateRouteFromLocal,
                    request.CreateRouteToLocal),
                user.Name ?? user.Username ?? "backoffice",
                cancellationToken)
            .ConfigureAwait(false);

        if (!result.Succeeded || result.Environment is null)
        {
            return BadRequest(new { errorCode = result.ErrorCode, message = result.Error });
        }

        return Ok(new PairingRedeemResponseModel
        {
            Environment = EnvironmentMapper.Map(result.Environment),
            Probe = result.Probe is null ? null : EnvironmentMapper.Map(result.Probe),
            ReplacedExisting = result.ReplacedExisting,
            RouteIds = result.RouteIds,
        });
    }

    /// <summary>
    /// Base URL peers will call. An explicit value wins; otherwise the current request origin is used,
    /// which is correct for a site reached on its real host name.
    /// </summary>
    private Uri? ResolveBaseUrl(string? requested, out string? error)
    {
        error = null;
        if (!string.IsNullOrWhiteSpace(requested))
        {
            if (!Uri.TryCreate(requested.Trim(), UriKind.Absolute, out Uri? parsed)
                || parsed.Scheme is not ("http" or "https"))
            {
                error = "Base URL must be an absolute http(s) URL, for example https://staging.example.com.";
                return null;
            }

            return new Uri(parsed.GetLeftPart(UriPartial.Authority), UriKind.Absolute);
        }

        if (!Request.Host.HasValue)
        {
            error = "This request has no host, so the base URL must be supplied explicitly.";
            return null;
        }

        return new Uri($"{Request.Scheme}://{Request.Host.Value}", UriKind.Absolute);
    }

    private IActionResult Forbid(string errorCode, string message) =>
        StatusCode(StatusCodes.Status403Forbidden, new { errorCode, message });

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
