using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Api.Models;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Inventory;
using UMBFY.Umbraco.ContentStudio.Inventory.Models;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Permission-scoped content inventory. Metadata only; never returns property values.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/inventory")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioInventoryController : ManagementApiControllerBase
{
    private readonly IContentInventoryService _inventory;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioInventoryController(
        IContentInventoryService inventory,
        IBackOfficeSecurityAccessor security)
    {
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioInventoryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Get(
        [FromQuery] int skip = 0,
        [FromQuery] int take = ContentInventoryQuery.DefaultTake,
        [FromQuery] string? search = null,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] string? documentTypeAlias = null,
        [FromQuery] string? publicationStatus = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryCurrentUser(out IUser user))
        {
            return Unauthorized();
        }

        var query = new ContentInventoryQuery
        {
            Skip = skip,
            Take = take,
            Search = search,
            SiteRootKey = siteRootKey,
            Culture = culture,
            DocumentTypeAlias = documentTypeAlias,
            PublicationStatus = publicationStatus,
        };

        ContentInventoryPage page = await _inventory.GetPageAsync(user, query, cancellationToken).ConfigureAwait(false);
        return Ok(ContentStudioInventoryResponse.From(page));
    }

    [HttpGet("{key:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentInventoryItem), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetByKey(
        Guid key,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default)
    {
        if (!TryCurrentUser(out IUser user))
        {
            return Unauthorized();
        }

        ContentInventoryItem? item = await _inventory.GetItemAsync(user, key, culture, cancellationToken).ConfigureAwait(false);
        return item is null ? NotFound() : Ok(item);
    }

    private bool TryCurrentUser(out IUser user)
    {
        user = _security.BackOfficeSecurity?.CurrentUser!;
        return user is not null;
    }
}
