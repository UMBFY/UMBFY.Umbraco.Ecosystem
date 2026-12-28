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
[VersionedApiBackOfficeRoute("umbfy/media-order/saved-searches")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class SavedSearchesController : ManagementApiControllerBase
{
    private readonly IMediaSavedSearchService _savedSearches;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<SavedSearchesController> _logger;

    public SavedSearchesController(
        IMediaSavedSearchService savedSearches,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<SavedSearchesController> logger)
    {
        _savedSearches = savedSearches;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<SavedSearchResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var items = await _savedSearches.ListAsync(user, cancellationToken).ConfigureAwait(false);
            return Ok(items.Select(SavedSearchResponse.From).ToList());
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order saved search list failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpGet("{searchKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SavedSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid searchKey, CancellationToken cancellationToken = default)
    {
        if (searchKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var dto = await _savedSearches.GetAsync(user, searchKey, cancellationToken).ConfigureAwait(false);
            return dto is null ? NotFound() : Ok(SavedSearchResponse.From(dto));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order saved search get failed for {SearchKey}", searchKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SavedSearchResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] SavedSearchWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var dto = await _savedSearches
                .CreateAsync(user, request.Name, request.DefinitionJson ?? "{}", cancellationToken)
                .ConfigureAwait(false);

            return Ok(SavedSearchResponse.From(dto));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order saved search create failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPut("{searchKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(
        Guid searchKey,
        [FromBody] SavedSearchWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        if (searchKey == Guid.Empty)
            return NotFound();

        if (request is null || string.IsNullOrWhiteSpace(request.Name))
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var updated = await _savedSearches
                .UpdateAsync(user, searchKey, request.Name, request.DefinitionJson ?? "{}", cancellationToken)
                .ConfigureAwait(false);

            return updated ? Ok() : NotFound();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order saved search update failed for {SearchKey}", searchKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpDelete("{searchKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid searchKey, CancellationToken cancellationToken = default)
    {
        if (searchKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var deleted = await _savedSearches.DeleteAsync(user, searchKey, cancellationToken).ConfigureAwait(false);
            return deleted ? Ok() : NotFound();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order saved search delete failed for {SearchKey}", searchKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

public sealed class SavedSearchWriteRequest
{
    public required string Name { get; init; }

    public string? DefinitionJson { get; init; }
}

public sealed class SavedSearchResponse
{
    public required Guid SearchKey { get; init; }

    public required string Name { get; init; }

    public required string DefinitionJson { get; init; }

    public required DateTime CreatedUtc { get; init; }

    public required DateTime UpdatedUtc { get; init; }

    public static SavedSearchResponse From(MediaSavedSearchDto dto) =>
        new()
        {
            SearchKey = dto.SearchKey,
            Name = dto.Name,
            DefinitionJson = dto.DefinitionJson,
            CreatedUtc = dto.CreatedUtc,
            UpdatedUtc = dto.UpdatedUtc,
        };
}
