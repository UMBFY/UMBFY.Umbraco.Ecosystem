using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>ENV-12 Management API for promotion route configuration.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/promotion-routes")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class PromotionRoutesController : ManagementApiControllerBase
{
    private readonly IPromotionRouteService _routes;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public PromotionRoutesController(
        IPromotionRouteService routes,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _routes = routes;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<PromotionRouteResponseModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<PromotionRoute> routes = await _routes.ListRoutesAsync(cancellationToken).ConfigureAwait(false);
        return Ok(routes.Select(DashboardMapper.Map).ToArray());
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PromotionRouteResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Upsert(
        [FromBody] UpsertPromotionRouteRequestModel? request,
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

        if (request is null)
        {
            return BadRequest();
        }

        try
        {
            PromotionRoute route = await _routes
                .UpsertRouteAsync(
                    request.SourceEnvironmentId,
                    request.TargetEnvironmentId,
                    request.IsEnabled,
                    actor: user.Name,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(DashboardMapper.Map(route));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { errorCode = "RouteRejected", message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "RouteRejected", message = ex.Message });
        }
    }

    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        bool deleted = await _routes.DeleteRouteAsync(id, cancellationToken).ConfigureAwait(false);
        return deleted ? NoContent() : NotFound();
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
