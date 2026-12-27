using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Remote;

/// <summary>
/// Inter-environment protocol API. Authenticated via configured API key.
/// Mutation is narrowly scoped to authenticated plan-step contracts with replay protection.
/// No generic remote command/script endpoint exists.
/// </summary>
[ApiController]
[Route(EnvironmentManagerConstants.RemoteProtocolRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager Remote")]
public sealed class RemoteProtocolController : ControllerBase
{
    private readonly LocalEnvironmentHealthService _local;
    private readonly ISnapshotCaptureService _snapshots;
    private readonly ISchemaMutationAdapter _mutations;
    private readonly IDeploymentStore _deployments;
    private readonly InboundAccessResolver _access;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IEnvironmentClusterProvider? _cluster;
    private readonly ILocalNodeIdentity? _localNode;
    private readonly ContentFileStore _files;

    public RemoteProtocolController(
        LocalEnvironmentHealthService local,
        ISnapshotCaptureService snapshots,
        ISchemaMutationAdapter mutations,
        IDeploymentStore deployments,
        InboundAccessResolver access,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        ContentFileStore files,
        IEnvironmentClusterProvider? cluster = null,
        ILocalNodeIdentity? localNode = null)
    {
        _local = local;
        _snapshots = snapshots;
        _mutations = mutations;
        _deployments = deployments;
        _access = access;
        _options = options;
        _files = files;
        _cluster = cluster;
        _localNode = localNode;
    }

    [HttpGet("identity")]
    [ProducesResponseType(typeof(RemoteIdentityResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetIdentity()
    {
        if (!await IsRemoteAuthorizedAsync().ConfigureAwait(false))
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.Enabled)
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
    public async Task<IActionResult> GetHealth()
    {
        if (!await IsRemoteAuthorizedAsync().ConfigureAwait(false))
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
    public async Task<IActionResult> GetCapabilities()
    {
        if (!await IsRemoteAuthorizedAsync().ConfigureAwait(false))
        {
            return Unauthorized();
        }

        return Ok(new RemoteCapabilitiesResponseModel
        {
            ProtocolVersion = Domain.Connection.ProtocolVersion.Current,
            Capabilities = await ResolveAccessAsync().ConfigureAwait(false) == InboundAccess.Deploy
                ? [.. EnvironmentCapabilityCatalog.LocalCapabilityNames, nameof(EnvironmentCapabilityKind.AcceptDeployments)]
                : EnvironmentCapabilityCatalog.LocalCapabilityNames.ToArray(),
        });
    }

    /// <summary>
    /// ENV-13: returns this node's identity metadata (not the logical environment identity alone).
    /// Does not expose sensitive infrastructure details.
    /// </summary>
    [HttpGet("node")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNode(CancellationToken cancellationToken = default)
    {
        if (!await IsRemoteAuthorizedAsync().ConfigureAwait(false))
        {
            return Unauthorized();
        }

        RemoteIdentityPayload identity = _local.GetIdentity();
        if (_cluster is not null)
        {
            Domain.Cluster.ClusterTopologyResult topology = await _cluster
                .DiscoverAsync(cancellationToken)
                .ConfigureAwait(false);
            Domain.Cluster.EnvironmentNode? self = topology.Nodes.FirstOrDefault(n =>
                _localNode is null
                || string.Equals(n.NodeIdentity, _localNode.NodeIdentity, StringComparison.Ordinal));
            return Ok(new
            {
                logicalEnvironmentIdentity = identity.Identity,
                nodeIdentity = self?.NodeIdentity ?? _localNode?.NodeIdentity,
                role = self?.Role.ToString() ?? "Unknown",
                healthStatus = self?.HealthStatus.ToString() ?? "Unknown",
                umbracoVersion = identity.UmbracoVersion,
                packageVersion = identity.PackageVersion,
                lastHeartbeatUtc = self?.LastHeartbeatUtc,
                clusterMode = topology.ClusterMode.ToString(),
                topologyConfidence = topology.Confidence.ToString(),
            });
        }

        return Ok(new
        {
            logicalEnvironmentIdentity = identity.Identity,
            nodeIdentity = _localNode?.NodeIdentity,
            role = "Unknown",
            healthStatus = "Unknown",
            umbracoVersion = identity.UmbracoVersion,
            packageVersion = identity.PackageVersion,
            clusterMode = "Unknown",
            topologyConfidence = "TopologyUnknown",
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
    public Task<IActionResult> GetSnapshot(CancellationToken cancellationToken = default) =>
        SnapshotAsync(scope: null, cancellationToken);

    /// <summary>As above, with the content and media of <paramref name="scope"/>. Changes nothing.</summary>
    [HttpPost("snapshot")]
    [ProducesResponseType(typeof(RemoteSnapshotResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetContentSnapshot(
        [FromBody] ContentScope scope,
        CancellationToken cancellationToken = default) =>
        // Content always takes a key: AllowUnauthenticatedRemoteReads was only ever about the schema.
        await ResolveAccessAsync().ConfigureAwait(false) == InboundAccess.None
            ? Unauthorized()
            : await SnapshotAsync(scope, cancellationToken).ConfigureAwait(false);

    /// <summary>A file that the given item uses.</summary>
    [HttpGet(ContentFileTransfer.FileRoute)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetContentFile(SnapshotItemKind kind, Guid key, string path)
    {
        if (await ResolveAccessAsync().ConfigureAwait(false) == InboundAccess.None)
        {
            return Unauthorized();
        }

        Stream? file = await _files.OpenAsync(kind, key, path).ConfigureAwait(false);
        return file is null ? NotFound() : File(file, "application/octet-stream");
    }

    /// <summary>Stores a file for an item that is deployed next. Follows the upload rules of this site.</summary>
    [HttpPut(ContentFileTransfer.FileRoute)]
    [DisableRequestSizeLimit]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<IActionResult> PutContentFile(string path, string sha256, CancellationToken cancellationToken = default)
    {
        if (DenyChange(await ResolveAccessAsync().ConfigureAwait(false)) is { } denied)
        {
            return denied;
        }

        string? problem = await _files.SaveAsync(path, sha256, Request.Body, cancellationToken).ConfigureAwait(false);
        return problem is null
            ? NoContent()
            : new ContentResult { StatusCode = StatusCodes.Status422UnprocessableEntity, Content = problem, ContentType = "text/plain" };
    }

    private async Task<IActionResult> SnapshotAsync(ContentScope? scope, CancellationToken cancellationToken)
    {
        if (!await IsRemoteAuthorizedAsync().ConfigureAwait(false))
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.Enabled)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        EnvironmentSnapshot snapshot = await _snapshots
            .BuildLocalInstallSnapshotAsync(scope, cancellationToken)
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

    /// <summary>
    /// Narrow ENV-09 remote mutation step. Caller supplies exact operation contract + expected fingerprint.
    /// Target independently revalidates identity, support, and current state. Replay-safe via receipt.
    /// </summary>
    [HttpPost("mutation/step")]
    [ProducesResponseType(typeof(RemoteMutationStepResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ExecuteMutationStep(
        [FromBody] RemoteMutationStepRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (DenyChange(await ResolveAccessAsync().ConfigureAwait(false)) is { } denied)
        {
            return denied;
        }

        if (!_options.CurrentValue.Enabled || request is null)
        {
            return BadRequest(new { errorCode = "InvalidRequest" });
        }

        RemoteIdentityPayload identity = _local.GetIdentity();
        if (!string.Equals(identity.Identity, request.ExpectedTargetIdentity, StringComparison.Ordinal))
        {
            return BadRequest(new { errorCode = "IdentityMismatch", message = "Target identity mismatch." });
        }

        if (!Enum.TryParse(request.Kind, true, out SnapshotItemKind kind)
            || !Enum.TryParse(request.Operation, true, out PlanOperation operation))
        {
            return BadRequest(new { errorCode = "CapabilityUnsupported" });
        }

        if (!_mutations.Supports(kind, operation))
        {
            return BadRequest(new { errorCode = "CapabilityUnsupported" });
        }

        RemoteExecutionReceipt? existing = await _deployments
            .GetReceiptAsync(request.DeploymentId, request.StepFingerprint, cancellationToken)
            .ConfigureAwait(false);
        if (existing?.Result is StepResult prior)
        {
            return Ok(new RemoteMutationStepResponseModel
            {
                DeploymentId = request.DeploymentId,
                StepFingerprint = request.StepFingerprint,
                Status = existing.Status.ToString(),
                Success = prior.Success,
                Message = prior.Message,
                FailureCode = prior.FailureCode.ToString(),
                ObservedFingerprint = prior.ObservedFingerprint,
                Replay = true,
            });
        }

        StepResult result = operation switch
        {
            PlanOperation.Create => await _mutations.CreateAsync(
                kind, request.Identity, request.LogicalAlias, request.CanonicalData ?? string.Empty, cancellationToken)
                .ConfigureAwait(false),
            PlanOperation.Update => await _mutations.UpdateAsync(
                kind, request.Identity, request.LogicalAlias, request.ExpectedFingerprint ?? string.Empty,
                request.CanonicalData ?? string.Empty, cancellationToken).ConfigureAwait(false),
            PlanOperation.Delete => await _mutations.DeleteAsync(
                kind, request.Identity, request.LogicalAlias, request.ExpectedFingerprint ?? string.Empty, cancellationToken)
                .ConfigureAwait(false),
            _ => new StepResult(false, operation, kind, request.Identity, null, null, null, "Unsupported",
                DeploymentFailureCode.CapabilityUnsupported),
        };

        var receipt = new RemoteExecutionReceipt(
            request.DeploymentId,
            request.StepFingerprint,
            identity.Identity,
            result.Success ? DeploymentStepStatus.Succeeded : DeploymentStepStatus.Failed,
            result,
            DateTimeOffset.UtcNow);
        await _deployments.SaveReceiptAsync(receipt, cancellationToken).ConfigureAwait(false);

        return Ok(new RemoteMutationStepResponseModel
        {
            DeploymentId = request.DeploymentId,
            StepFingerprint = request.StepFingerprint,
            Status = receipt.Status.ToString(),
            Success = result.Success,
            Message = result.Message,
            FailureCode = result.FailureCode.ToString(),
            ObservedFingerprint = result.ObservedFingerprint,
            Replay = false,
        });
    }

    /// <summary>Null when the caller may change this site.</summary>
    private IActionResult? DenyChange(InboundAccess access) => access switch
    {
        InboundAccess.Deploy => null,
        InboundAccess.None => Unauthorized(),
        _ => StatusCode(
            StatusCodes.Status403Forbidden,
            new
            {
                errorCode = InboundAccessResolver.NotAcceptedErrorCode,
                message = _options.CurrentValue.AllowInboundDeployments
                    ? "This key can only compare. Create a connection code that allows deployments on the target site."
                    : "The target site does not accept deployments. Turn on \"Accept deployments\" in its Environment Manager settings.",
            }),
    };

    private async Task<bool> IsRemoteAuthorizedAsync()
    {
        EnvironmentManagerOptions options = _options.CurrentValue;
        if (options.AllowUnauthenticatedRemoteReads)
        {
            return true;
        }

        return await ResolveAccessAsync().ConfigureAwait(false) != InboundAccess.None;
    }

    private Task<InboundAccess> ResolveAccessAsync() => _access.ResolveAsync(ReadProvidedApiKey());

    private string? ReadProvidedApiKey()
    {
        if (Request.Headers.TryGetValue(EnvironmentManagerConstants.ApiKeyHeaderName, out var headerValues))
        {
            return headerValues.FirstOrDefault();
        }

        if (Request.Headers.TryGetValue("Authorization", out var authValues))
        {
            string? auth = authValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(auth)
                && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                return auth["Bearer ".Length..].Trim();
            }
        }

        return null;
    }
}

public sealed class RemoteMutationStepRequestModel
{
    public Guid DeploymentId { get; set; }
    public string StepFingerprint { get; set; } = string.Empty;
    public string ExpectedTargetIdentity { get; set; } = string.Empty;
    public string Operation { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Identity { get; set; } = string.Empty;
    public string? LogicalAlias { get; set; }
    public string? ExpectedFingerprint { get; set; }
    public string? CanonicalData { get; set; }
}

public sealed class RemoteMutationStepResponseModel
{
    public Guid DeploymentId { get; set; }
    public string StepFingerprint { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? FailureCode { get; set; }
    public string? ObservedFingerprint { get; set; }
    public bool Replay { get; set; }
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
