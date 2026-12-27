using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>ENV-04 Management API for baselines and read-only drift detection.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class DriftController : ManagementApiControllerBase
{
    private readonly EnvironmentRegistryService _environments;
    private readonly IEnvironmentDriftService _drift;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public DriftController(
        EnvironmentRegistryService environments,
        IEnvironmentDriftService drift,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _environments = environments;
        _drift = drift;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("environments/{environmentId:guid}/baseline")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BaselineResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetBaseline(Guid environmentId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        EnvironmentBaseline? baseline = await _drift.GetBaselineAsync(environmentId, cancellationToken).ConfigureAwait(false);
        return baseline is null ? NotFound() : Ok(DriftMapper.MapBaseline(baseline));
    }

    [HttpPost("environments/{environmentId:guid}/baseline")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BaselineResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> SetBaseline(
        Guid environmentId,
        [FromBody] SetBaselineRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (PermissionResults.DenyUnless(CurrentUser(), EnvironmentManagerPermissions.ManageEnvironments) is { } denied)
        {
            return denied;
        }

        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (request is null || request.SnapshotId == Guid.Empty)
        {
            return BadRequest(new { errorCode = "SnapshotRequired", message = "snapshotId is required." });
        }

        try
        {
            EnvironmentBaseline baseline = await _drift
                .SetBaselineAsync(environmentId, request.SnapshotId, request.Reason, user.Name, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DriftMapper.MapBaseline(baseline));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "BaselineRejected", message = ex.Message });
        }
    }

    [HttpGet("environments/{environmentId:guid}/baseline/history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(BaselineHistoryResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> BaselineHistory(
        Guid environmentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<BaselineHistoryEntry> items = await _drift
            .GetBaselineHistoryAsync(environmentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(new BaselineHistoryResponseModel
        {
            Items = items.Select(DriftMapper.MapHistory).ToArray(),
        });
    }

    [HttpPost("environments/{environmentId:guid}/drift/check")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftCheckResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckDrift(
        Guid environmentId,
        [FromBody] DriftCheckRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        request ??= new DriftCheckRequestModel();
        try
        {
            DriftCheck check = await _drift
                .CheckDriftAsync(
                    environmentId,
                    request.CurrentSnapshotId,
                    request.CaptureFreshSnapshot,
                    user.Name,
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(DriftMapper.MapCheck(check));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already running", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { errorCode = "AlreadyRunning", message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "DriftCheckRejected", message = ex.Message });
        }
    }

    [HttpGet("environments/{environmentId:guid}/drift")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftSummaryResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetDriftSummary(Guid environmentId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        DriftSummary summary = await _drift.GetSummaryAsync(environmentId, cancellationToken).ConfigureAwait(false);
        return Ok(DriftMapper.MapSummary(summary));
    }

    [HttpGet("environments/{environmentId:guid}/drift/history")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftChecksListResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> DriftHistory(
        Guid environmentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<DriftCheck> items = await _drift.ListChecksAsync(environmentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(new DriftChecksListResponseModel
        {
            Items = items.Select(DriftMapper.MapCheck).ToArray(),
        });
    }

    [HttpGet("environments/{environmentId:guid}/drift/findings")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftFindingsListResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListFindings(
        Guid environmentId,
        [FromQuery] string? status = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? kind = null,
        [FromQuery] string? differenceState = null,
        [FromQuery] string? search = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        DriftFindingStatus? statusFilter = ParseEnum<DriftFindingStatus>(status);
        DriftSeverity? severityFilter = ParseEnum<DriftSeverity>(severity);
        SnapshotItemKind? kindFilter = ParseEnum<SnapshotItemKind>(kind);

        IReadOnlyList<DriftFinding> items = await _drift
            .ListFindingsAsync(environmentId, statusFilter, severityFilter, kindFilter, differenceState, search, skip, take, cancellationToken)
            .ConfigureAwait(false);

        return Ok(new DriftFindingsListResponseModel
        {
            Items = items.Select(DriftMapper.MapFinding).ToArray(),
            Total = items.Count,
        });
    }

    [HttpGet("environments/{environmentId:guid}/drift/events")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftEventsListResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> ListEvents(
        Guid environmentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        IReadOnlyList<DriftEvent> items = await _drift.ListEventsAsync(environmentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        return Ok(new DriftEventsListResponseModel
        {
            Items = items.Select(DriftMapper.MapEvent).ToArray(),
        });
    }

    [HttpGet("drift/checks/{checkId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftCheckResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCheck(Guid checkId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        DriftCheck? check = await _drift.GetCheckAsync(checkId, cancellationToken).ConfigureAwait(false);
        return check is null ? NotFound() : Ok(DriftMapper.MapCheck(check));
    }

    [HttpGet("drift/findings/{findingId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftFindingResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetFinding(Guid findingId, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        DriftFinding? finding = await _drift.GetFindingAsync(findingId, cancellationToken).ConfigureAwait(false);
        return finding is null ? NotFound() : Ok(DriftMapper.MapFinding(finding));
    }

    [HttpPost("drift/findings/{findingId:guid}/acknowledge")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DriftFindingResponseModel), StatusCodes.Status200OK)]
    public async Task<IActionResult> Acknowledge(
        Guid findingId,
        [FromBody] AcknowledgeDriftRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        try
        {
            DriftFinding finding = await _drift
                .AcknowledgeFindingAsync(findingId, request?.Note, user.Name, cancellationToken)
                .ConfigureAwait(false);
            return Ok(DriftMapper.MapFinding(finding));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { errorCode = "AcknowledgeRejected", message = ex.Message });
        }
    }

    private static TEnum? ParseEnum<TEnum>(string? value)
        where TEnum : struct, Enum =>
        !string.IsNullOrWhiteSpace(value) && Enum.TryParse(value, true, out TEnum parsed)
            ? parsed
            : null;

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
