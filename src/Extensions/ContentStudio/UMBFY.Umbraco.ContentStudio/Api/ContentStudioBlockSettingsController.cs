using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Saves what people change about a block type. Reading is part of the component intelligence catalogue.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/component-intelligence")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageMappings)]
public sealed class ContentStudioBlockSettingsController : ManagementApiControllerBase
{
    private readonly IBlockSettingsService _settings;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioBlockSettingsController(IBlockSettingsService settings, IBackOfficeSecurityAccessor security)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    /// <summary>Replaces the settings of a block type. What is left out, or equals the automatic behaviour, becomes automatic.</summary>
    [HttpPut("{contentTypeKey:guid}/settings")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentIntelligenceEntry), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Save(
        Guid contentTypeKey, [FromBody] BlockSettingsWriteRequest request, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is not { } user)
            return Unauthorized();
        try
        {
            return await _settings.SaveAsync(contentTypeKey, request, user.Key, cancellationToken).ConfigureAwait(false) is { } entry
                ? Ok(entry)
                : NotFound();
        }
        catch (ComponentIntelligenceValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ComponentIntelligenceConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
