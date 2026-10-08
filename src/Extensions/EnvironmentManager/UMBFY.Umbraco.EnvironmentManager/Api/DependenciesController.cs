using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-05 Management API for read-only dependency graph analysis.
/// Never mutates Source or Target Umbraco state.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class DependenciesController : ManagementApiControllerBase
{
    private readonly IEnvironmentDependencyService _dependencies;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public DependenciesController(
        IEnvironmentDependencyService dependencies,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _dependencies = dependencies;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("snapshots/{snapshotId:guid}/dependencies")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DependencyAnalysisResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSnapshotDependencies(
        Guid snapshotId,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            DependencyAnalysis analysis = await _dependencies
                .AnalyzeSnapshotAsync(snapshotId, persist: true, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DependencyMapper.Map(analysis));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DependencyRejected", message = ex.Message });
        }
    }

    [HttpGet("snapshots/{snapshotId:guid}/dependencies/{identity}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DependencyEdgePageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetItemDependencies(
        Guid snapshotId,
        string identity,
        [FromQuery] bool transitive = false,
        [FromQuery] SnapshotItemKind? kind = null,
        [FromQuery] DependencyType? dependencyType = null,
        [FromQuery] DependencyResolution? resolution = null,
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
            DependencyNodePage page = await _dependencies
                .GetDependenciesAsync(
                    snapshotId,
                    Uri.UnescapeDataString(identity),
                    transitive,
                    kind,
                    dependencyType,
                    resolution,
                    search,
                    skip,
                    take,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(DependencyMapper.MapPage(page));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DependencyRejected", message = ex.Message });
        }
    }

    [HttpGet("snapshots/{snapshotId:guid}/dependents/{identity}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DependencyEdgePageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetItemDependents(
        Guid snapshotId,
        string identity,
        [FromQuery] bool transitive = false,
        [FromQuery] SnapshotItemKind? kind = null,
        [FromQuery] DependencyType? dependencyType = null,
        [FromQuery] DependencyResolution? resolution = null,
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
            DependencyNodePage page = await _dependencies
                .GetDependentsAsync(
                    snapshotId,
                    Uri.UnescapeDataString(identity),
                    transitive,
                    kind,
                    dependencyType,
                    resolution,
                    search,
                    skip,
                    take,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(DependencyMapper.MapPage(page));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DependencyRejected", message = ex.Message });
        }
    }

    [HttpGet("comparisons/{comparisonId:guid}/dependencies")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DependencyAnalysisResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetComparisonDependencies(
        Guid comparisonId,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        try
        {
            DependencyAnalysis analysis = await _dependencies
                .AnalyzeComparisonAsync(comparisonId, persist: true, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DependencyMapper.Map(analysis));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DependencyRejected", message = ex.Message });
        }
    }

    [HttpGet("comparisons/{comparisonId:guid}/missing-dependencies")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MissingDependencyPageResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetMissingDependencies(
        Guid comparisonId,
        [FromQuery] SnapshotItemKind? kind = null,
        [FromQuery] DependencyType? dependencyType = null,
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
            MissingDependencyPage page = await _dependencies
                .GetMissingDependenciesAsync(comparisonId, kind, dependencyType, search, skip, take, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DependencyMapper.MapMissingPage(page));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DependencyRejected", message = ex.Message });
        }
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
