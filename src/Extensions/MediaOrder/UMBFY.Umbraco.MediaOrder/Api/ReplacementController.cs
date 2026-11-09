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
[VersionedApiBackOfficeRoute("umbfy/media-order/media")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessMedia)]
public sealed class ReplacementController : ManagementApiControllerBase
{
    private readonly IMediaReplacementService _replacement;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<ReplacementController> _logger;

    public ReplacementController(
        IMediaReplacementService replacement,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<ReplacementController> logger)
    {
        _replacement = replacement;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpPost("{mediaKey:guid}/replace")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaReplacementResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Replace(
        Guid mediaKey,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return NotFound();

        if (file is null || file.Length == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            await using var stream = file.OpenReadStream();
            var result = await _replacement
                .ReplaceAsync(user, mediaKey, stream, file.FileName, cancellationToken)
                .ConfigureAwait(false);

            if (result.Success)
                return Ok(result);

            return result.ErrorCode switch
            {
                // Collapse NotFound and Unauthorized to NotFound to avoid existence disclosure.
                MediaReplacementError.NotFound or MediaReplacementError.Unauthorized => NotFound(),
                MediaReplacementError.EmptyFile
                    or MediaReplacementError.InvalidExtension
                    or MediaReplacementError.FileTooLarge
                    or MediaReplacementError.TypeMismatch => BadRequest(result),
                _ => Problem(statusCode: StatusCodes.Status500InternalServerError),
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order replace failed for {MediaKey}", mediaKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}
