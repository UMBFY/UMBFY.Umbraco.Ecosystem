using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>Convenience Source→Target compare using latest successful snapshots.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/environments/{sourceId:guid}/compare/{targetId:guid}")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class EnvironmentCompareController : ManagementApiControllerBase
{
    private readonly IEnvironmentComparisonService _comparisons;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public EnvironmentCompareController(
        IEnvironmentComparisonService comparisons,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _comparisons = comparisons;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComparisonSummaryResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CompareLatest(
        Guid sourceId,
        Guid targetId,
        CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        try
        {
            EnvironmentComparison comparison = await _comparisons
                .CompareAsync(
                    new ComparisonRequest(sourceId, targetId, UseLatestSuccessfulSnapshots: true),
                    actor: user.Name,
                    cancellationToken)
                .ConfigureAwait(false);

            return StatusCode(StatusCodes.Status201Created, ComparisonMapper.MapSummary(comparison));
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
}
