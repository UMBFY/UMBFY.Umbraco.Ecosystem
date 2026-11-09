using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/folder-preferences")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class FolderPreferencesController : ManagementApiControllerBase
{
    private readonly IMediaFolderPreferenceService _folderPreferences;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<FolderPreferencesController> _logger;

    public FolderPreferencesController(
        IMediaFolderPreferenceService folderPreferences,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<FolderPreferencesController> logger)
    {
        _folderPreferences = folderPreferences;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet("{folderKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FolderPreferenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid folderKey, CancellationToken cancellationToken = default)
    {
        if (folderKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var dto = await _folderPreferences.GetAsync(user, folderKey, cancellationToken).ConfigureAwait(false);
            return dto is null ? NotFound() : Ok(FolderPreferenceResponse.From(dto));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order folder preference get failed for {FolderKey}", folderKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPut("{folderKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FolderPreferenceResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Put(
        Guid folderKey,
        [FromBody] FolderPreferenceWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (folderKey == Guid.Empty)
            return NotFound();

        if (request is null
            || string.IsNullOrWhiteSpace(request.SortField)
            || string.IsNullOrWhiteSpace(request.SortDirection))
        {
            return BadRequest();
        }

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var dto = await _folderPreferences
                .UpsertAsync(user, folderKey, request.SortField, request.SortDirection, request.ViewMode, cancellationToken)
                .ConfigureAwait(false);

            // A null result means the preference could not be saved (feature disabled or forbidden).
            // Collapse to NotFound to avoid existence disclosure.
            return dto is null ? NotFound() : Ok(FolderPreferenceResponse.From(dto));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order folder preference upsert failed for {FolderKey}", folderKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpDelete("{folderKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid folderKey, CancellationToken cancellationToken = default)
    {
        if (folderKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var deleted = await _folderPreferences.DeleteAsync(user, folderKey, cancellationToken).ConfigureAwait(false);
            return deleted ? Ok() : NotFound();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order folder preference delete failed for {FolderKey}", folderKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

public sealed class FolderPreferenceWriteRequest
{
    public required string SortField { get; init; }

    public required string SortDirection { get; init; }

    public string? ViewMode { get; init; }
}

public sealed class FolderPreferenceResponse
{
    public required Guid FolderKey { get; init; }

    public required string SortField { get; init; }

    public required string SortDirection { get; init; }

    public string? ViewMode { get; init; }

    public required DateTime UpdatedUtc { get; init; }

    public static FolderPreferenceResponse From(MediaFolderPreferenceDto dto) =>
        new()
        {
            FolderKey = dto.FolderKey,
            SortField = dto.SortField,
            SortDirection = dto.SortDirection,
            ViewMode = dto.ViewMode,
            UpdatedUtc = dto.UpdatedUtc,
        };
}
