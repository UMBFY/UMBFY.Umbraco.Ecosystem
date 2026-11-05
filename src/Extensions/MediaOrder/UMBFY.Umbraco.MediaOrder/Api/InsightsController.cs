using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/insights")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
public sealed class InsightsController : ManagementApiControllerBase
{
    private readonly IMediaInsightsService _insights;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<InsightsController> _logger;

    public InsightsController(
        IMediaInsightsService insights,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<InsightsController> logger)
    {
        _insights = insights;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaInsights), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _insights.GetInsightsAsync(user, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order insights query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
