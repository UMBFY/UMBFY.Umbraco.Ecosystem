using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.SiteBuilder.VisualEdit;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>
/// SK-VE-01: authenticated draft block HTML rendering for the Visual Editor canvas.
/// Never saves or publishes — accepts ephemeral property bags only.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/draft-render")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StarterKitDraftRenderController : ManagementApiControllerBase
{
    private readonly IDraftBlockRenderService _renderer;
    private readonly IThemeAuthorizationService _authorization;

    public StarterKitDraftRenderController(IDraftBlockRenderService renderer, IThemeAuthorizationService authorization)
    {
        _renderer = renderer;
        _authorization = authorization;
    }

    [HttpPost("block")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DraftBlockRenderResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RenderBlock([FromBody] DraftBlockRenderRequest request, CancellationToken cancellationToken)
    {
        if (!_authorization.CanRead(_authorization.CurrentUser))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.ContentTypeAlias))
        {
            return BadRequest(new { error = "contentTypeAlias is required." });
        }

        DraftBlockRenderResult result = await _renderer.RenderAsync(request, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(result.Error) && string.IsNullOrEmpty(result.Html))
        {
            return BadRequest(result);
        }

        Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        Response.Headers.Pragma = "no-cache";
        return Ok(result);
    }
}
