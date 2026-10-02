using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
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
    private readonly IOptions<EnvironmentManagerOptions> _options;

    public RemoteProtocolController(
        LocalEnvironmentHealthService local,
        IOptions<EnvironmentManagerOptions> options)
    {
        _local = local;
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
