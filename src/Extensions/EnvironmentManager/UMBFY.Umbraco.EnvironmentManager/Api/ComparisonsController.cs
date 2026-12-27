using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-03 Management API for read-only environment comparison.
/// Never mutates Source or Target Umbraco state.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/comparisons")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class ComparisonsController : ManagementApiControllerBase
{
    private readonly IEnvironmentComparisonService _comparisons;
    private readonly ContentScopeAccess _contentAccess;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ComparisonsController(
        IEnvironmentComparisonService comparisons,
        ContentScopeAccess contentAccess,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _comparisons = comparisons;
        _contentAccess = contentAccess;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComparisonSummaryResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create(
        [FromBody] ComparisonCreateRequestModel request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (request is null)
        {
            return BadRequest();
        }

        try
        {
            EnvironmentComparison comparison = await _comparisons
                .CompareAsync(
                    new ComparisonRequest(
                        request.SourceEnvironmentId,
                        request.TargetEnvironmentId,
                        request.SourceSnapshotId,
                        request.TargetSnapshotId,
                        request.UseLatestSuccessfulSnapshots),
                    actor: user.Name,
                    cancellationToken)
                .ConfigureAwait(false);

            return CreatedAtAction(
                nameof(GetById),
                new { comparisonId = comparison.Id },
                ComparisonMapper.MapSummary(comparison));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ComparisonRejected", message = ex.Message });
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { errorCode = "ComparisonRejected", message = ex.Message });
        }
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComparisonListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? sourceEnvironmentId = null,
        [FromQuery] Guid? targetEnvironmentId = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<ComparisonListEntry> items = await _comparisons
            .ListAsync(sourceEnvironmentId, targetEnvironmentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        int total = await _comparisons
            .CountAsync(sourceEnvironmentId, targetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);

        return Ok(new ComparisonListResponseModel
        {
            Items = items.Select(ComparisonMapper.MapListEntry).ToArray(),
            Total = total,
        });
    }

    [HttpGet("{comparisonId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComparisonDetailResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid comparisonId,
        [FromQuery] string? state = null,
        [FromQuery] string? kind = null,
        [FromQuery] string? search = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        DifferenceState? stateFilter = null;
        if (!string.IsNullOrWhiteSpace(state)
            && Enum.TryParse(state, ignoreCase: true, out DifferenceState parsedState))
        {
            stateFilter = parsedState;
        }

        SnapshotItemKind? kindFilter = null;
        if (!string.IsNullOrWhiteSpace(kind)
            && Enum.TryParse(kind, ignoreCase: true, out SnapshotItemKind parsedKind))
        {
            kindFilter = parsedKind;
        }

        try
        {
            ComparisonDetailPage page = await _comparisons
                .GetDifferencesAsync(comparisonId, stateFilter, kindFilter, search, skip, take, cancellationToken)
                .ConfigureAwait(false);

            if (!_contentAccess.MayRead(user, page.Comparison))
            {
                return PermissionResults.ContentOutOfReach();
            }

            return Ok(new ComparisonDetailResponseModel
            {
                Comparison = ComparisonMapper.MapSummary(page.Comparison),
                Differences = page.Differences.Select(ComparisonMapper.MapDifference).ToArray(),
                TotalFiltered = page.TotalFiltered,
                Skip = Math.Max(0, skip),
                Take = Math.Clamp(take, 1, 200),
            });
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
