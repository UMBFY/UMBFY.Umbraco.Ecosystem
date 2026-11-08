using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/query")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class QueryController : ManagementApiControllerBase
{
    private readonly IMediaQueryService _query;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<QueryController> _logger;

    public QueryController(
        IMediaQueryService query,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<QueryController> logger)
    {
        _query = query;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaQueryResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Query(
        [FromBody] MediaQueryRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _query.QueryAsync(user, request, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
