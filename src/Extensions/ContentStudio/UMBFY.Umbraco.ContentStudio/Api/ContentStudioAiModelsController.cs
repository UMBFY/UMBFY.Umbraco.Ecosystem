using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Routing;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// The AI models an editor can choose from, and which one a form starts with. Only administrators change that, or switch an
/// AI connector on or off.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/models")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
public sealed class ContentStudioAiModelsController : ManagementApiControllerBase
{
    private readonly IAiRoutingService _routing;
    private readonly IContentStudioAccessService _access;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioAiModelsController(
        IAiRoutingService routing, IContentStudioAccessService access, IBackOfficeSecurityAccessor security)
    {
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiChoicesView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get([FromQuery] Guid siteRootKey, CancellationToken cancellationToken = default) =>
        OnSiteAsync(siteRootKey, async user =>
            Ok(await _routing.GetAsync(siteRootKey, user, cancellationToken).ConfigureAwait(false)), cancellationToken);

    [HttpPut]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConnections)]
    [ProducesResponseType(typeof(AiChoicesView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Save([FromBody] AiDefaultsWriteRequest request, CancellationToken cancellationToken = default) =>
        OnSiteAsync(request.SiteRootKey, async user =>
            Ok(await _routing.SaveAsync(request, user, cancellationToken).ConfigureAwait(false)), cancellationToken);

    [HttpGet("connectors")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConnections)]
    [ProducesResponseType(typeof(IReadOnlyList<AiConnectorView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Connectors(CancellationToken cancellationToken = default) =>
        Ok(await _routing.ListConnectorsAsync(cancellationToken).ConfigureAwait(false));

    [HttpPut("connectors/{providerId}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConnections)]
    [ProducesResponseType(typeof(IReadOnlyList<AiConnectorView>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetConnector(string providerId, [FromQuery] bool enabled, CancellationToken cancellationToken = default)
    {
        if (_security.BackOfficeSecurity?.CurrentUser is not { } user)
            return Unauthorized();
        try
        {
            await _routing.SetConnectorEnabledAsync(providerId, enabled, user.Key, cancellationToken).ConfigureAwait(false);
        }
        catch (AiConnectionNotFoundException)
        {
            return NotFound();
        }

        return Ok(await _routing.ListConnectorsAsync(cancellationToken).ConfigureAwait(false));
    }

    private async Task<IActionResult> OnSiteAsync(Guid siteRootKey, Func<IUser, Task<IActionResult>> action, CancellationToken cancellationToken)
    {
        if (_security.BackOfficeSecurity?.CurrentUser is not { } user)
            return Unauthorized();
        if (siteRootKey == Guid.Empty || !await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            return NotFound();
        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (AiConnectionConcurrencyException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status409Conflict, title: "The choices were changed");
        }
        catch (AiConnectionValidationException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status400BadRequest, title: "Invalid choice");
        }
    }
}
