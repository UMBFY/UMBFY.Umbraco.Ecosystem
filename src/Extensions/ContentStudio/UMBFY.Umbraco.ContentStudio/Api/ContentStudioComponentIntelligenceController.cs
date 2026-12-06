using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Read-only Component Intelligence catalogue (M4.1). No AI calls, no content mutation,
/// no document-type creation.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/component-intelligence")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioComponentIntelligenceController : ManagementApiControllerBase
{
    private readonly IComponentIntelligenceService _intelligence;

    public ContentStudioComponentIntelligenceController(IComponentIntelligenceService intelligence)
    {
        _intelligence = intelligence ?? throw new ArgumentNullException(nameof(intelligence));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentIntelligenceCatalogue), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCatalogue(CancellationToken cancellationToken)
    {
        ComponentIntelligenceCatalogue catalogue =
            await _intelligence.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        return Ok(catalogue);
    }

    [HttpGet("{contentTypeKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentIntelligenceEntry), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetEntry(Guid contentTypeKey, CancellationToken cancellationToken)
    {
        ComponentIntelligenceEntry? entry =
            await _intelligence.GetEntryAsync(contentTypeKey, cancellationToken).ConfigureAwait(false);
        return entry is null ? NotFound() : Ok(entry);
    }
}
