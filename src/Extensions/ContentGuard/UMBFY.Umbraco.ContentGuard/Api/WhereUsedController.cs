using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/where-used")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class WhereUsedController : ManagementApiControllerBase
{
    private readonly IWhereUsedService _whereUsed;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<WhereUsedController> _logger;

    public WhereUsedController(
        IWhereUsedService whereUsed,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<WhereUsedController> logger)
    {
        _whereUsed = whereUsed;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(WhereUsedResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        [FromQuery] Guid targetKey,
        [FromQuery] string targetKind,
        [FromQuery] int skip = 0,
        [FromQuery] int take = WhereUsedQueryOptions.DefaultTake,
        CancellationToken cancellationToken = default)
    {
        if (targetKey == Guid.Empty)
            return BadRequest();

        if (!TryParseTargetKind(targetKind, out var kind))
            return BadRequest();

        if (skip < 0 || take < 1 || take > WhereUsedQueryOptions.MaxTake)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            var options = WhereUsedQueryOptions.Create(skip, take);
            var result = await _whereUsed
                .GetWhereUsedAsync(targetKey, kind, options, user, cancellationToken)
                .ConfigureAwait(false);

            return result.Status switch
            {
                WhereUsedStatus.Success => Ok(Map(result)),
                WhereUsedStatus.InvalidRequest => BadRequest(),
                // Forbidden target is collapsed to NotFound to avoid existence disclosure.
                WhereUsedStatus.TargetNotFound or WhereUsedStatus.TargetForbidden => NotFound(),
                _ => NotFound(),
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard Where Used query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static bool TryParseTargetKind(string? value, out DependencyTargetKind kind)
    {
        kind = DependencyTargetKind.Content;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (value.Equals("content", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Content;
            return true;
        }

        if (value.Equals("media", StringComparison.OrdinalIgnoreCase))
        {
            kind = DependencyTargetKind.Media;
            return true;
        }

        return false;
    }

    private static WhereUsedResponseModel Map(WhereUsedResult result) =>
        new()
        {
            TargetKey = result.TargetKey,
            TargetKind = WhereUsedItemResponseModel.FormatTargetKind(result.TargetKind),
            Items = result.Items.Select(WhereUsedItemResponseModel.From).ToList(),
            Total = result.Total,
            Skip = result.Skip,
            Take = result.Take,
            IndexHealthy = result.IndexHealthy,
            IndexMayBeStale = result.IndexMayBeStale,
        };
}
