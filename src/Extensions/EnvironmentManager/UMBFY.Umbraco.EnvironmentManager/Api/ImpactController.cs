using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-06 Management API for read-only impact and risk analysis.
/// Never mutates Source or Target Umbraco state.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class ImpactController : ManagementApiControllerBase
{
    private readonly IEnvironmentImpactService _impact;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ImpactController(
        IEnvironmentImpactService impact,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _impact = impact;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost("comparisons/{comparisonId:guid}/impact")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ImpactAnalysisResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Analyze(
        Guid comparisonId,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            ImpactAnalysis analysis = await _impact
                .AnalyzeAsync(comparisonId, persist: true, includeDriftContext: true, cancellationToken)
                .ConfigureAwait(false);
            return Ok(ImpactMapper.Map(analysis));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ImpactRejected", message = ex.Message });
        }
    }

    [HttpGet("comparisons/{comparisonId:guid}/impact")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ImpactAnalysisResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetForComparison(
        Guid comparisonId,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        ImpactAnalysis? analysis = await _impact.GetForComparisonAsync(comparisonId, cancellationToken)
            .ConfigureAwait(false);
        if (analysis is null)
        {
            // Lazy-run analysis when none persisted yet
            try
            {
                analysis = await _impact
                    .AnalyzeAsync(comparisonId, persist: true, includeDriftContext: true, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (InvalidOperationException)
            {
                return NotFound();
            }
        }

        return Ok(ImpactMapper.Map(analysis));
    }

    [HttpGet("impact/{impactId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ImpactAnalysisResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetById(
        Guid impactId,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        ImpactAnalysis? analysis = await _impact.GetAsync(impactId, cancellationToken).ConfigureAwait(false);
        return analysis is null ? NotFound() : Ok(ImpactMapper.Map(analysis));
    }

    [HttpGet("impact/{impactId:guid}/findings")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ImpactFindingPageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetFindings(
        Guid impactId,
        [FromQuery] ImpactRiskLevel? riskLevel = null,
        [FromQuery] ImpactDisposition? disposition = null,
        [FromQuery] ChangeNature? changeNature = null,
        [FromQuery] DifferenceState? differenceState = null,
        [FromQuery] SnapshotItemKind? kind = null,
        [FromQuery] bool? destructiveOnly = null,
        [FromQuery] string? search = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            ImpactFindingPage page = await _impact
                .GetFindingsAsync(
                    impactId,
                    riskLevel,
                    disposition,
                    changeNature,
                    differenceState,
                    kind,
                    destructiveOnly,
                    search,
                    skip,
                    take,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(ImpactMapper.MapPage(page));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "ImpactRejected", message = ex.Message });
        }
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
