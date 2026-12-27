using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Remote;

/// <summary>
/// Disposable ENV-02.1 live-validation endpoints.
/// Enabled only when <see cref="LiveValidationOptions.Enabled"/> is true.
/// Authenticated with the same API key as the read-only remote protocol.
/// </summary>
[ApiController]
[Route(EnvironmentManagerConstants.RemoteProtocolRoutePrefix + "/live-validation")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager Live Validation")]
public sealed class LiveValidationController : ControllerBase
{
    private readonly IEnvironmentManagerLiveValidationService _validation;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;

    public LiveValidationController(
        IEnvironmentManagerLiveValidationService validation,
        IOptionsMonitor<EnvironmentManagerOptions> options)
    {
        _validation = validation;
        _options = options;
    }

    [HttpGet("runtime")]
    [ProducesResponseType(typeof(LiveValidationRuntimeStatus), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetRuntime(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.GetRuntimeStatusAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("seed")]
    [ProducesResponseType(typeof(LiveValidationSeedResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Seed(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.SeedControlledSchemaAsync(cancellationToken).ConfigureAwait(false));
    }

    /// <summary>
    /// Applies the controlled local semantic schema change used by ENV-02.1 A→C proof.
    /// Local disposable fixture only — not a remote mutation endpoint.
    /// </summary>
    [HttpPost("apply-semantic-change")]
    [ProducesResponseType(typeof(LiveValidationMutationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ApplyControlledSemanticChange(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.ApplyControlledSemanticChangeAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("capture")]
    [ProducesResponseType(typeof(LiveSnapshotSummaryModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Capture(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        EnvironmentSnapshot snapshot = await _validation.CapturePersistedSnapshotAsync(cancellationToken)
            .ConfigureAwait(false);
        return Ok(ToSummary(snapshot));
    }

    [HttpPost("proof/local")]
    [ProducesResponseType(typeof(LiveDeterminismProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunLocalProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunLocalDeterminismProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/remote")]
    [ProducesResponseType(typeof(LiveRemoteProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunRemoteProof(
        [FromBody] LiveRemoteProofRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.RemoteEndpoint)
            || !Uri.TryCreate(request.RemoteEndpoint, UriKind.Absolute, out Uri? endpoint)
            || string.IsNullOrWhiteSpace(request.RemoteApiKey)
            || string.IsNullOrWhiteSpace(request.ExpectedRemoteIdentity))
        {
            return BadRequest("remoteEndpoint, remoteApiKey, and expectedRemoteIdentity are required.");
        }

        return Ok(await _validation
            .RunRemoteSnapshotProofAsync(
                endpoint,
                request.RemoteApiKey,
                request.ExpectedRemoteIdentity,
                cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost("proof/negative-identity")]
    [ProducesResponseType(typeof(LiveNegativeProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunNegativeIdentity(
        [FromBody] LiveRemoteProofRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.RemoteEndpoint)
            || !Uri.TryCreate(request.RemoteEndpoint, UriKind.Absolute, out Uri? endpoint)
            || string.IsNullOrWhiteSpace(request.RemoteApiKey)
            || string.IsNullOrWhiteSpace(request.ExpectedRemoteIdentity))
        {
            return BadRequest("remoteEndpoint, remoteApiKey, and expectedRemoteIdentity (wrong identity) are required.");
        }

        return Ok(await _validation
            .RunNegativeIdentityProofAsync(
                endpoint,
                request.RemoteApiKey,
                request.ExpectedRemoteIdentity,
                cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost("proof/integrity")]
    [ProducesResponseType(typeof(LiveNegativeProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunIntegrity(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunIntegrityTamperProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("seed-comparison-extras")]
    [ProducesResponseType(typeof(LiveValidationSeedResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SeedComparisonExtras(
        [FromBody] LiveComparisonExtrasRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Role))
        {
            return BadRequest("role is required (source|target).");
        }

        return Ok(await _validation.SeedComparisonExtrasAsync(request.Role, cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/comparison-historical")]
    [ProducesResponseType(typeof(LiveComparisonProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunHistoricalComparison(
        [FromBody] LiveHistoricalComparisonRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null || request.SourceSnapshotId == Guid.Empty || request.TargetSnapshotId == Guid.Empty)
        {
            return BadRequest("sourceSnapshotId and targetSnapshotId are required.");
        }

        return Ok(await _validation
            .RunHistoricalComparisonProofAsync(request.SourceSnapshotId, request.TargetSnapshotId, cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost("proof/comparison")]
    [ProducesResponseType(typeof(LiveComparisonProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunLiveComparison(
        [FromBody] LiveRemoteProofRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.RemoteEndpoint)
            || !Uri.TryCreate(request.RemoteEndpoint, UriKind.Absolute, out Uri? endpoint)
            || string.IsNullOrWhiteSpace(request.RemoteApiKey)
            || string.IsNullOrWhiteSpace(request.ExpectedRemoteIdentity))
        {
            return BadRequest("remoteEndpoint, remoteApiKey, and expectedRemoteIdentity are required.");
        }

        return Ok(await _validation
            .RunLiveComparisonProofAsync(
                endpoint,
                request.RemoteApiKey,
                request.ExpectedRemoteIdentity,
                cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost("proof/drift")]
    [ProducesResponseType(typeof(LiveDriftProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunDriftProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunDriftProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/dependencies")]
    [ProducesResponseType(typeof(LiveDependencyProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunDependencyProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunDependencyProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/impact")]
    [ProducesResponseType(typeof(LiveImpactProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunImpactProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunImpactProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/planning")]
    [ProducesResponseType(typeof(LivePlanningProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunPlanningProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunPlanningProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/approval")]
    [ProducesResponseType(typeof(LiveApprovalProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunApprovalProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunApprovalProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/execution")]
    [ProducesResponseType(typeof(LiveExecutionProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunExecutionProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunExecutionProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/verification")]
    [ProducesResponseType(typeof(LiveVerificationProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunVerificationProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunVerificationProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/recovery")]
    [ProducesResponseType(typeof(LiveRecoveryProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunRecoveryProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunRecoveryProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/dashboard")]
    [ProducesResponseType(typeof(LiveDashboardProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunDashboardProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunDashboardProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/cluster")]
    [ProducesResponseType(typeof(LiveClusterProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunClusterProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunClusterProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/licensing")]
    [ProducesResponseType(typeof(LiveLicensingProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunLicensingProof(
        [FromBody] LiveLicensingProofRequestModel? request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        // The proof runs on localhost, where nothing needs a licence. Let it ask as a live site.
        HostString host = Request.Host;
        Request.Host = new HostString("licensing-proof.example");
        try
        {
            return Ok(await _validation
                .RunLicensingProofAsync(request?.SignedEnvelopeJson, cancellationToken)
                .ConfigureAwait(false));
        }
        finally
        {
            Request.Host = host;
        }
    }

    [HttpPost("proof/mutation-coverage")]
    [ProducesResponseType(typeof(LiveMutationCoverageProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunMutationCoverageProof(CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(await _validation.RunMutationCoverageProofAsync(cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("proof/bootstrap-execute")]
    [ProducesResponseType(typeof(LiveBootstrapExecuteProofResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RunBootstrapExecuteProof(
        [FromBody] LiveRemoteProofRequestModel request,
        CancellationToken cancellationToken = default)
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        if (request is null
            || string.IsNullOrWhiteSpace(request.RemoteEndpoint)
            || string.IsNullOrWhiteSpace(request.RemoteApiKey)
            || string.IsNullOrWhiteSpace(request.ExpectedRemoteIdentity))
        {
            return BadRequest(new { error = "RemoteEndpoint, RemoteApiKey, and ExpectedRemoteIdentity are required." });
        }

        if (!Uri.TryCreate(request.RemoteEndpoint, UriKind.Absolute, out Uri? remoteUri))
        {
            return BadRequest(new { error = "RemoteEndpoint must be an absolute URI." });
        }

        return Ok(await _validation
            .RunBootstrapExecuteProofAsync(
                remoteUri,
                request.RemoteApiKey,
                request.ExpectedRemoteIdentity,
                cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpGet("safety")]
    [ProducesResponseType(typeof(LiveSafetyStatusModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public IActionResult GetSafety()
    {
        if (!IsAuthorized())
        {
            return Unauthorized();
        }

        if (!_options.CurrentValue.LiveValidation.Enabled)
        {
            return NotFound();
        }

        return Ok(new LiveSafetyStatusModel
        {
            RemoteMutationPossible = _validation.IsRemoteMutationPossible(),
        });
    }

    private bool IsAuthorized()
    {
        EnvironmentManagerOptions options = _options.CurrentValue;
        if (options.AllowUnauthenticatedRemoteReads && options.LiveValidation.Enabled)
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

    private static LiveSnapshotSummaryModel ToSummary(EnvironmentSnapshot snapshot) =>
        new()
        {
            SnapshotId = snapshot.SnapshotId,
            EnvironmentId = snapshot.EnvironmentId,
            Status = snapshot.Status.ToString(),
            ItemCount = snapshot.ItemCount,
            SchemaVersion = snapshot.SchemaVersion,
            StateFingerprint = snapshot.StateFingerprint,
            RemoteEnvironmentIdentity = snapshot.RemoteEnvironmentIdentity,
            UmbracoVersion = snapshot.UmbracoVersion,
            PackageVersion = snapshot.PackageVersion,
            ErrorCode = snapshot.ErrorCode,
            ErrorMessage = snapshot.ErrorMessage,
            CollectorDurationsMs = snapshot.CollectorDurationsMs.ToDictionary(
                k => k.Key,
                v => v.Value,
                StringComparer.Ordinal),
        };
}

public sealed class LiveRemoteProofRequestModel
{
    public string? RemoteEndpoint { get; set; }

    public string? RemoteApiKey { get; set; }

    public string? ExpectedRemoteIdentity { get; set; }
}

public sealed class LiveLicensingProofRequestModel
{
    public string? SignedEnvelopeJson { get; set; }
}

public sealed class LiveComparisonExtrasRequestModel
{
    public string? Role { get; set; }
}

public sealed class LiveHistoricalComparisonRequestModel
{
    public Guid SourceSnapshotId { get; set; }

    public Guid TargetSnapshotId { get; set; }
}

public sealed class LiveSnapshotSummaryModel
{
    public required Guid SnapshotId { get; init; }

    public required Guid EnvironmentId { get; init; }

    public required string Status { get; init; }

    public required int ItemCount { get; init; }

    public required string SchemaVersion { get; init; }

    public required string StateFingerprint { get; init; }

    public string? RemoteEnvironmentIdentity { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? PackageVersion { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }

    public required Dictionary<string, long> CollectorDurationsMs { get; init; }
}

public sealed class LiveSafetyStatusModel
{
    public required bool RemoteMutationPossible { get; init; }
}
