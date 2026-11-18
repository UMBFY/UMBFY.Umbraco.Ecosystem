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
[VersionedApiBackOfficeRoute("umbfy/media-order/duplicates")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessMedia)]
public sealed class DuplicatesController : ManagementApiControllerBase
{
    private readonly IMediaDuplicateService _duplicates;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<DuplicatesController> _logger;

    public DuplicatesController(
        IMediaDuplicateService duplicates,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<DuplicatesController> logger)
    {
        _duplicates = duplicates;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaDuplicateReport), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 25,
        CancellationToken cancellationToken = default)
    {
        if (skip < 0 || take < 1)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _duplicates.GetDuplicatesAsync(user, skip, take, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order duplicates query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
