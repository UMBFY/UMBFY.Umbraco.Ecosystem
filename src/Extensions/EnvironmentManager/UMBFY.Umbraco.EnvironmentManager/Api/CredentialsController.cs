using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-12 credential administration. GET never returns plaintext secrets.
/// Rotate/generate return plaintext once in the response body only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class CredentialsController : ManagementApiControllerBase
{
    private readonly ICredentialAdministrationService _credentials;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public CredentialsController(
        ICredentialAdministrationService credentials,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _credentials = credentials;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("environments/{id:guid}/credentials")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<CredentialMetadataResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(Guid id, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        IReadOnlyList<CredentialMetadata> items = await _credentials
            .ListCredentialMetadataAsync(id, cancellationToken)
            .ConfigureAwait(false);
        return Ok(items.Select(DashboardMapper.Map).ToArray());
    }

    [HttpPost("environments/{id:guid}/credentials/rotate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(CredentialRotationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Rotate(Guid id, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        try
        {
            CredentialRotationResult result = await _credentials
                .RotateApiKeyAsync(id, user.Name ?? user.Username ?? "backoffice", cancellationToken)
                .ConfigureAwait(false);
            return Ok(DashboardMapper.Map(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "CredentialRejected", message = ex.Message });
        }
    }

    [HttpPost("environments/{id:guid}/credentials/revoke")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        try
        {
            await _credentials
                .RevokeApiKeyAsync(id, user.Name ?? user.Username ?? "backoffice", cancellationToken)
                .ConfigureAwait(false);
            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "CredentialRejected", message = ex.Message });
        }
    }

    [HttpPost("local/credentials/generate")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(CredentialRotationResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GenerateLocalInbound(
        [FromQuery] bool allowDeployments = false,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        CredentialRotationResult result = await _credentials
            .GenerateLocalRemoteApiKeyAsync(
                allowDeployments ? InboundAccess.Deploy : InboundAccess.Read,
                user.Name ?? user.Username ?? "backoffice",
                cancellationToken)
            .ConfigureAwait(false);
        return Ok(DashboardMapper.Map(result));
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
