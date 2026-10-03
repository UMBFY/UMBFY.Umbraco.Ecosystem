using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Remote;

/// <summary>
/// Read-only inter-environment protocol API. Authenticates via configured API key.
/// Exposes no secrets, connection strings, filesystem paths, or mutation operations.
/// </summary>
[ApiController]
[Route(EnvironmentManagerConstants.RemoteProtocolRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager Remote")]
public sealed class RemoteProtocolController : ControllerBase
{
    private readonly LocalEnvironmentHealthService _local;
    private readonly ISnapshotCaptureService _snapshots;
    private readonly IOptions<EnvironmentManagerOptions> _options;

    public RemoteProtocolController(
        LocalEnvironmentHealthService local,
        ISnapshotCaptureService snapshots,
        IOptions<EnvironmentManagerOptions> options)
    {
        _local = local;
        _snapshots = snapshots;
        _options = options;
    }

    [HttpGet("identity")]
    [ProducesResponseType(typeof(RemoteIdentityResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public IActionResult GetIdentity()
    {
        if (!IsRemoteAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.Value.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        RemoteIdentityPayload identity = _local.GetIdentity();
        return Ok(new RemoteIdentityResponseModel
        {
            Identity = identity.Identity,
            DisplayName = identity.DisplayName,
            EnvironmentType = identity.EnvironmentType,
            ProtocolVersion = identity.ProtocolVersion,
            PackageVersion = identity.PackageVersion,
            UmbracoVersion = identity.UmbracoVersion,
        });
    }

    [HttpGet("health")]
    [ProducesResponseType(typeof(RemoteHealthResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetHealth()
    {
        if (!IsRemoteAuthorized())
        {
            return Unauthorized();
        }

        EnvironmentHealthReport report = _local.GetHealth();
        return Ok(new RemoteHealthResponseModel
        {
            Overall = report.Overall.ToString(),
            CheckedUtc = report.CheckedUtc,
            Checks = report.Checks.Select(c => new RemoteHealthCheckResponseModel
            {
                Key = c.Key,
                State = c.State.ToString(),
                Description = c.Description,
            }).ToArray(),
        });
    }

    [HttpGet("capabilities")]
    [ProducesResponseType(typeof(RemoteCapabilitiesResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetCapabilities()
    {
        if (!IsRemoteAuthorized())
        {
            return Unauthorized();
        }

        return Ok(new RemoteCapabilitiesResponseModel
        {
            ProtocolVersion = Domain.Connection.ProtocolVersion.Current,
            Capabilities = EnvironmentCapabilityCatalog.LocalCapabilityNames.ToArray(),
        });
    }

    /// <summary>
    /// Returns a read-only deterministic snapshot of this installation.
    /// Does not modify local Umbraco state.
    /// </summary>
    [HttpGet("snapshot")]
    [ProducesResponseType(typeof(RemoteSnapshotResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetSnapshot(CancellationToken cancellationToken = default)
    {
        if (!IsRemoteAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.Value.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        EnvironmentSnapshot snapshot = await _snapshots
            .BuildLocalInstallSnapshotAsync(cancellationToken)
            .ConfigureAwait(false);

        RemoteIdentityPayload identity = _local.GetIdentity();
        return Ok(new RemoteSnapshotResponseModel
        {
            SnapshotId = snapshot.SnapshotId,
            EnvironmentId = snapshot.EnvironmentId,
            CapturedUtc = snapshot.CapturedUtc,
            SchemaVersion = snapshot.SchemaVersion,
            Status = snapshot.Status.ToString(),
            RemoteEnvironmentIdentity = identity.Identity,
            UmbracoVersion = snapshot.UmbracoVersion ?? identity.UmbracoVersion,
            PackageVersion = snapshot.PackageVersion ?? identity.PackageVersion,
            StateFingerprint = snapshot.StateFingerprint,
            ErrorCode = snapshot.ErrorCode,
            ErrorMessage = snapshot.ErrorMessage,
            Items = snapshot.Items.Select(i => new RemoteSnapshotItemResponseModel
            {
                Kind = i.Kind.ToString(),
                StableKey = i.StableKey,
                DisplayName = i.DisplayName,
                Fingerprint = i.Fingerprint,
                ParentIdentity = i.ParentIdentity,
                CanonicalData = i.CanonicalData,
                LogicalAlias = i.LogicalAlias,
                Attributes = i.Attributes.Count == 0
                    ? null
                    : i.Attributes.ToDictionary(k => k.Key, v => v.Value, StringComparer.Ordinal),
            }).ToArray(),
        });
    }

    private bool IsRemoteAuthorized()
    {
        EnvironmentManagerOptions options = _options.Value;
        if (options.AllowUnauthenticatedRemoteReads)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(options.RemoteApiKey))
        {
            return false;
        }

        string? provided = null;
        if (Request.Headers.TryGetValue(EnvironmentManagerConstants.ApiKeyHeaderName, out var headerValues))
        {
            provided = headerValues.FirstOrDefault();
        }
        else if (Request.Headers.TryGetValue("Authorization", out var authValues))
        {
            string? auth = authValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(auth)
                && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                provided = auth["Bearer ".Length..].Trim();
            }
        }

        return !string.IsNullOrWhiteSpace(provided)
               && string.Equals(provided, options.RemoteApiKey, StringComparison.Ordinal);
    }
}

public sealed class RemoteIdentityResponseModel
{
    public required string Identity { get; init; }

    public string? DisplayName { get; init; }

    public required string EnvironmentType { get; init; }

    public required int ProtocolVersion { get; init; }

    public required string PackageVersion { get; init; }

    public required string UmbracoVersion { get; init; }
}

public sealed class RemoteHealthResponseModel
{
    public required string Overall { get; init; }

    public required DateTimeOffset CheckedUtc { get; init; }

    public required RemoteHealthCheckResponseModel[] Checks { get; init; }
}

public sealed class RemoteHealthCheckResponseModel
{
    public required string Key { get; init; }

    public required string State { get; init; }

    public required string Description { get; init; }
}

public sealed class RemoteCapabilitiesResponseModel
{
    public required int ProtocolVersion { get; init; }

    public required string[] Capabilities { get; init; }
}

public sealed class RemoteSnapshotResponseModel
{
    public required Guid SnapshotId { get; init; }

    public required Guid EnvironmentId { get; init; }

    public required DateTimeOffset CapturedUtc { get; init; }

    public required string SchemaVersion { get; init; }

    public required string Status { get; init; }

    public string? RemoteEnvironmentIdentity { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? PackageVersion { get; init; }

    public required string StateFingerprint { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }

    public required RemoteSnapshotItemResponseModel[] Items { get; init; }
}

public sealed class RemoteSnapshotItemResponseModel
{
    public required string Kind { get; init; }

    public required string StableKey { get; init; }

    public required string DisplayName { get; init; }

    public required string Fingerprint { get; init; }

    public string? ParentIdentity { get; init; }

    public string? CanonicalData { get; init; }

    public string? LogicalAlias { get; init; }

    public Dictionary<string, string>? Attributes { get; init; }
}
