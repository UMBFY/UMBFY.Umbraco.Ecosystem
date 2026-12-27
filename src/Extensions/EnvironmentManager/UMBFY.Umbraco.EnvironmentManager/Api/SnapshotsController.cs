using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>
/// ENV-02 Management API for read-only snapshot capture and history.
/// POST captures a snapshot; it does not mutate the inspected environment.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/environments/{environmentId:guid}/snapshots")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class SnapshotsController : ManagementApiControllerBase
{
    private readonly EnvironmentRegistryService _environments;
    private readonly ISnapshotCaptureService _snapshots;
    private readonly ContentScopeAccess _contentAccess;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public SnapshotsController(
        EnvironmentRegistryService environments,
        ISnapshotCaptureService snapshots,
        ContentScopeAccess contentAccess,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _environments = environments;
        _snapshots = snapshots;
        _contentAccess = contentAccess;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SnapshotDetailResponseModel), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Capture(Guid environmentId, CancellationToken cancellationToken = default)
    {
        var user = CurrentUser();
        if (user is null)
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        try
        {
            EnvironmentSnapshot snapshot = await _snapshots
                .CaptureAsync(environmentId, actor: user.Name, cancellationToken)
                .ConfigureAwait(false);

            return CreatedAtAction(
                nameof(GetById),
                new { environmentId, snapshotId = snapshot.SnapshotId },
                SnapshotMapper.MapDetail(snapshot, includeCanonicalData: false));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already running", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(new { errorCode = "AlreadyRunning", message = ex.Message });
        }
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SnapshotListResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> List(
        Guid environmentId,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        IReadOnlyList<SnapshotListEntry> entries = await _snapshots
            .ListAsync(environmentId, skip, take, cancellationToken)
            .ConfigureAwait(false);
        int total = await _snapshots.CountAsync(environmentId, cancellationToken).ConfigureAwait(false);

        return Ok(new SnapshotListResponseModel
        {
            EnvironmentId = environmentId,
            Items = entries.Select(SnapshotMapper.MapSummary).ToArray(),
            Total = total,
            Skip = skip,
            Take = take,
        });
    }

    [HttpGet("latest")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SnapshotDetailResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLatest(Guid environmentId, CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        EnvironmentSnapshot? snapshot = await _snapshots.GetLatestAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);
        return snapshot is null
            ? NotFound()
            : Ok(SnapshotMapper.MapDetail(snapshot, includeCanonicalData: false));
    }

    [HttpGet("{snapshotId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SnapshotDetailResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(
        Guid environmentId,
        Guid snapshotId,
        [FromQuery] bool includeCanonicalData = false,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (await _environments.GetAsync(environmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            return NotFound();
        }

        EnvironmentSnapshot? snapshot = await _snapshots
            .GetAsync(environmentId, snapshotId, cancellationToken)
            .ConfigureAwait(false);
        if (snapshot is null)
        {
            return NotFound();
        }

        return _contentAccess.MayRead(CurrentUser()!, snapshot)
            ? Ok(SnapshotMapper.MapDetail(snapshot, includeCanonicalData))
            : PermissionResults.ContentOutOfReach();
    }

    private bool IsAuthorized() => CurrentUser() is not null;

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}

internal static class SnapshotMapper
{
    public static SnapshotSummaryResponseModel MapSummary(SnapshotListEntry entry) =>
        new()
        {
            SnapshotId = entry.SnapshotId,
            EnvironmentId = entry.EnvironmentId,
            CapturedUtc = entry.CapturedUtc,
            Status = entry.Status.ToString(),
            SchemaVersion = entry.SchemaVersion,
            StateFingerprint = entry.StateFingerprint,
            ItemCount = entry.ItemCount,
            UmbracoVersion = entry.UmbracoVersion,
            PackageVersion = entry.PackageVersion,
            RemoteEnvironmentIdentity = entry.RemoteEnvironmentIdentity,
            ErrorCode = entry.ErrorCode,
        };

    public static SnapshotDetailResponseModel MapDetail(EnvironmentSnapshot snapshot, bool includeCanonicalData) =>
        new()
        {
            SnapshotId = snapshot.SnapshotId,
            EnvironmentId = snapshot.EnvironmentId,
            CapturedUtc = snapshot.CapturedUtc,
            Status = snapshot.Status.ToString(),
            SchemaVersion = snapshot.SchemaVersion,
            StateFingerprint = snapshot.StateFingerprint,
            ItemCount = snapshot.ItemCount,
            UmbracoVersion = snapshot.UmbracoVersion,
            PackageVersion = snapshot.PackageVersion,
            RemoteEnvironmentIdentity = snapshot.RemoteEnvironmentIdentity,
            ErrorCode = snapshot.ErrorCode,
            ErrorMessage = snapshot.ErrorMessage,
            CollectorDurationsMs = snapshot.CollectorDurationsMs,
            Items = snapshot.Items.Select(i => new SnapshotItemResponseModel
            {
                Kind = i.Kind.ToString(),
                StableKey = i.StableKey,
                DisplayName = i.DisplayName,
                Fingerprint = i.Fingerprint,
                ParentIdentity = i.ParentIdentity,
                LogicalAlias = i.LogicalAlias,
                CanonicalData = includeCanonicalData ? i.CanonicalData : null,
            }).ToArray(),
        };
}
