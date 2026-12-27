using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Snapshots;

/// <summary>
/// Read-only snapshot orchestrator. Controllers must not contain collection logic.
/// </summary>
public sealed class SnapshotCaptureService : ISnapshotCaptureService
{
    private readonly ConcurrentDictionary<Guid, byte> _inFlight = new();
    private readonly IEnvironmentRegistry _registry;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IRemoteEnvironmentClient _remoteClient;
    private readonly ISnapshotStore _store;
    private readonly IEnumerable<ISnapshotCollector> _collectors;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IEnvironmentManagerModule _module;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly SnapshotIntegrityValidator _integrity;
    private readonly ContentSnapshotReader _content;
    private readonly ILogger<SnapshotCaptureService> _logger;

    public SnapshotCaptureService(
        IEnvironmentRegistry registry,
        IEnvironmentCredentialStore credentials,
        IRemoteEnvironmentClient remoteClient,
        ISnapshotStore store,
        IEnumerable<ISnapshotCollector> collectors,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IEnvironmentManagerModule module,
        IUmbracoVersion umbracoVersion,
        SnapshotIntegrityValidator integrity,
        ContentSnapshotReader content,
        ILogger<SnapshotCaptureService> logger)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _remoteClient = Ensure.NotNull(remoteClient, nameof(remoteClient));
        _store = Ensure.NotNull(store, nameof(store));
        _collectors = Ensure.NotNull(collectors, nameof(collectors));
        _options = Ensure.NotNull(options, nameof(options));
        _module = Ensure.NotNull(module, nameof(module));
        _umbracoVersion = Ensure.NotNull(umbracoVersion, nameof(umbracoVersion));
        _integrity = Ensure.NotNull(integrity, nameof(integrity));
        _content = Ensure.NotNull(content, nameof(content));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public Task<EnvironmentSnapshot> CaptureAsync(
        Guid environmentId,
        string? actor = null,
        CancellationToken cancellationToken = default) =>
        CaptureAsync(environmentId, scope: null, actor, cancellationToken);

    public async Task<EnvironmentSnapshot> CaptureAsync(
        Guid environmentId,
        ContentScope? scope,
        string? actor,
        CancellationToken cancellationToken)
    {
        ManagedEnvironment environment = await _registry.GetByIdAsync(environmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Environment '{environmentId}' was not found.");

        if (!_inFlight.TryAdd(environmentId, 0))
        {
            throw new InvalidOperationException("A snapshot capture is already running for this environment.");
        }

        try
        {
            bool local = IsLocalTarget(environment);
            EnvironmentSnapshot snapshot = local
                ? await CaptureLocalAsync(environment, scope, cancellationToken).ConfigureAwait(false)
                : await CaptureRemoteAsync(environment, scope, cancellationToken).ConfigureAwait(false);

            if (snapshot.IsSuccessful)
            {
                SnapshotIntegrityValidator.ValidationResult validation = _integrity.Validate(snapshot, environment);
                if (!validation.IsValid)
                {
                    snapshot = Fail(environment, validation.ErrorCode!, validation.ErrorMessage!);
                }
            }

            return await _store.SaveAsync(snapshot, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _inFlight.TryRemove(environmentId, out _);
        }
    }

    public Task<EnvironmentSnapshot?> GetAsync(Guid environmentId, Guid snapshotId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(environmentId, snapshotId, cancellationToken);

    public Task<EnvironmentSnapshot?> GetLatestAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        _store.GetLatestSuccessfulAsync(environmentId, cancellationToken);

    public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _store.ListAsync(environmentId, skip, take, cancellationToken);

    public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
        _store.CountAsync(environmentId, cancellationToken);

    public async Task<EnvironmentSnapshot> BuildLocalInstallSnapshotAsync(
        ContentScope? scope = null,
        CancellationToken cancellationToken = default)
    {
        // Sentinel environment id for ephemeral local install snapshots (not persisted by this method).
        var localEnvironment = new ManagedEnvironment(
            Guid.Parse("00000000-0000-0000-0000-000000000001"),
            "Local Install",
            EnvironmentType.Local,
            endpoint: null,
            isEnabled: true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            createdBy: null,
            updatedBy: null,
            EnvironmentConnectionState.Empty);

        return await CaptureLocalAsync(localEnvironment, scope, cancellationToken).ConfigureAwait(false);
    }

    private bool IsLocalTarget(ManagedEnvironment environment)
    {
        string localIdentity = _options.CurrentValue.LocalIdentity?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(environment.Connection.VerifiedRemoteIdentity)
            && string.Equals(environment.Connection.VerifiedRemoteIdentity, localIdentity, StringComparison.Ordinal))
        {
            return true;
        }

        if (environment.Type == EnvironmentType.Local && environment.Endpoint is null)
        {
            return true;
        }

        if (environment.Endpoint is not null
            && Security.RemoteEndpointValidator.IsLoopbackHost(environment.Endpoint.Host)
            && string.Equals(environment.Connection.ExpectedRemoteIdentity, localIdentity, StringComparison.Ordinal))
        {
            return true;
        }

        // Explicit: no endpoint and no remote identity → treat as local registry target for this install.
        return environment.Endpoint is null;
    }

    private async Task<EnvironmentSnapshot> CaptureLocalAsync(
        ManagedEnvironment environment,
        ContentScope? scope,
        CancellationToken cancellationToken)
    {
        var items = new List<SnapshotItem>();
        var timings = new Dictionary<string, long>(StringComparer.Ordinal);
        var total = Stopwatch.StartNew();

        foreach (ISnapshotCollector collector in _collectors)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sw = Stopwatch.StartNew();
            try
            {
                IReadOnlyList<SnapshotItem> collected = await collector.CollectAsync(cancellationToken).ConfigureAwait(false);
                items.AddRange(collected);
                timings[collector.Name] = sw.ElapsedMilliseconds;
                _logger.LogInformation(
                    "Environment Manager snapshot collector {Collector} completed with {Count} items in {ElapsedMs}ms",
                    collector.Name,
                    collected.Count,
                    sw.ElapsedMilliseconds);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return new EnvironmentSnapshot(
                    Guid.NewGuid(),
                    environment.Id,
                    DateTimeOffset.UtcNow,
                    SnapshotSchemaVersion.CurrentLabel,
                    Array.Empty<SnapshotItem>(),
                    SnapshotCaptureStatus.Cancelled,
                    _options.CurrentValue.LocalIdentity,
                    _umbracoVersion.Version.ToString(3),
                    _module.Version,
                    errorCode: "Cancelled",
                    errorMessage: "Snapshot capture was cancelled.",
                    collectorDurationsMs: timings);
            }
            catch (Exception ex)
            {
                timings[collector.Name] = sw.ElapsedMilliseconds;
                _logger.LogError(ex, "Environment Manager snapshot collector {Collector} failed", collector.Name);
                if (collector.IsRequired)
                {
                    return new EnvironmentSnapshot(
                        Guid.NewGuid(),
                        environment.Id,
                        DateTimeOffset.UtcNow,
                        SnapshotSchemaVersion.CurrentLabel,
                        Array.Empty<SnapshotItem>(),
                        SnapshotCaptureStatus.Failed,
                        _options.CurrentValue.LocalIdentity,
                        _umbracoVersion.Version.ToString(3),
                        _module.Version,
                        errorCode: "CollectorFailed",
                        errorMessage: $"Required collector '{collector.Name}' failed.",
                        collectorDurationsMs: timings);
                }
            }
        }

        if (scope is not null)
        {
            var sw = Stopwatch.StartNew();
            try
            {
                items.AddRange(await _content.ReadAsync(scope, cancellationToken).ConfigureAwait(false));
                timings["Content"] = sw.ElapsedMilliseconds;
            }
            catch (InvalidOperationException ex)
            {
                return Fail(environment, "ContentNotRead", ex.Message);
            }
        }

        total.Stop();
        timings["__total"] = total.ElapsedMilliseconds;
        _logger.LogInformation(
            "Environment Manager local snapshot for {EnvironmentId} collected {Count} items in {ElapsedMs}ms",
            environment.Id,
            items.Count,
            total.ElapsedMilliseconds);

        return new EnvironmentSnapshot(
            Guid.NewGuid(),
            environment.Id,
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            items,
            SnapshotCaptureStatus.Completed,
            _options.CurrentValue.LocalIdentity,
            _umbracoVersion.Version.ToString(3),
            _module.Version,
            collectorDurationsMs: timings,
            scope: scope);
    }

    private async Task<EnvironmentSnapshot> CaptureRemoteAsync(
        ManagedEnvironment environment,
        ContentScope? scope,
        CancellationToken cancellationToken)
    {
        if (environment.Endpoint is null)
        {
            return Fail(environment, "NotConfigured", "Remote endpoint is not configured.");
        }

        string? apiKey = null;
        if (environment.Connection.AuthenticationType == AuthenticationType.ApiKey)
        {
            if (string.IsNullOrWhiteSpace(environment.Connection.CredentialReference))
            {
                return Fail(environment, "NotConfigured", "API key is not configured.");
            }

            apiKey = await _credentials
                .GetApiKeyAsync(environment.Id, environment.Connection.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
        }

        var request = new RemoteConnectionRequest(
            environment.Endpoint,
            environment.Connection.AuthenticationType,
            apiKey);

        try
        {
            RemoteIdentityResponse identity = await _remoteClient.GetIdentityAsync(request, cancellationToken)
                .ConfigureAwait(false);

            if (ProtocolVersion.Evaluate(identity.ProtocolVersion) == ProtocolCompatibility.Incompatible)
            {
                return Fail(environment, "Incompatible", $"Unsupported protocol version {identity.ProtocolVersion}.");
            }

            if (!string.IsNullOrWhiteSpace(environment.Connection.ExpectedRemoteIdentity)
                && !string.Equals(identity.Identity, environment.Connection.ExpectedRemoteIdentity, StringComparison.Ordinal))
            {
                return Fail(
                    environment,
                    "IdentityMismatch",
                    $"Expected {environment.Connection.ExpectedRemoteIdentity}, detected {identity.Identity}.");
            }

            if (!string.IsNullOrWhiteSpace(environment.Connection.VerifiedRemoteIdentity)
                && !string.Equals(identity.Identity, environment.Connection.VerifiedRemoteIdentity, StringComparison.Ordinal))
            {
                return Fail(
                    environment,
                    "IdentityMismatch",
                    $"Expected {environment.Connection.VerifiedRemoteIdentity}, detected {identity.Identity}.");
            }

            EnvironmentSnapshot remote = await _remoteClient.GetSnapshotAsync(request, scope, cancellationToken)
                .ConfigureAwait(false);

            // Re-bind to local registration id while preserving remote identity + state fingerprint.
            var rebound = new EnvironmentSnapshot(
                Guid.NewGuid(),
                environment.Id,
                DateTimeOffset.UtcNow,
                remote.SchemaVersion,
                remote.Items,
                remote.Status,
                identity.Identity,
                remote.UmbracoVersion ?? identity.UmbracoVersion,
                remote.PackageVersion ?? identity.PackageVersion,
                remote.StateFingerprint,
                remote.ErrorCode,
                remote.ErrorMessage,
                remote.CollectorDurationsMs,
                scope);

            SnapshotIntegrityValidator.ValidationResult validation = _integrity.Validate(
                rebound,
                environment,
                expectedRemoteIdentity: identity.Identity);
            if (!validation.IsValid)
            {
                return Fail(environment, validation.ErrorCode!, validation.ErrorMessage!);
            }

            return rebound;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new EnvironmentSnapshot(
                Guid.NewGuid(),
                environment.Id,
                DateTimeOffset.UtcNow,
                SnapshotSchemaVersion.CurrentLabel,
                Array.Empty<SnapshotItem>(),
                SnapshotCaptureStatus.Cancelled,
                errorCode: "Cancelled",
                errorMessage: "Snapshot capture was cancelled.");
        }
        catch (RemoteEnvironmentClientException ex)
        {
            return Fail(environment, ex.Status.ToString(), ex.Message);
        }
    }

    private static EnvironmentSnapshot Fail(ManagedEnvironment environment, string code, string message) =>
        new(
            Guid.NewGuid(),
            environment.Id,
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            Array.Empty<SnapshotItem>(),
            SnapshotCaptureStatus.Failed,
            environment.Connection.VerifiedRemoteIdentity ?? environment.Connection.ExpectedRemoteIdentity,
            errorCode: code,
            errorMessage: message);
}

public sealed class SnapshotIntegrityValidator
{
    public ValidationResult Validate(
        EnvironmentSnapshot snapshot,
        ManagedEnvironment environment,
        string? expectedRemoteIdentity = null)
    {
        if (snapshot.Status != SnapshotCaptureStatus.Completed)
        {
            return ValidationResult.Ok();
        }

        if (!SnapshotSchemaVersion.IsCompatible(snapshot.SchemaVersion))
        {
            return ValidationResult.Fail("SnapshotSchemaIncompatible", $"Unsupported snapshot schema '{snapshot.SchemaVersion}'.");
        }

        if (snapshot.ItemCount != snapshot.Items.Count)
        {
            return ValidationResult.Fail("SnapshotIntegrityFailure", "Item count mismatch.");
        }

        foreach (SnapshotItem item in snapshot.Items)
        {
            if (string.IsNullOrWhiteSpace(item.StableKey) || string.IsNullOrWhiteSpace(item.Fingerprint))
            {
                return ValidationResult.Fail("SnapshotIntegrityFailure", "Snapshot item is missing required fields.");
            }

            if (!string.IsNullOrEmpty(item.CanonicalData))
            {
                string expected = SnapshotFingerprint.ComputeItemFingerprint(
                    SnapshotSchemaVersion.CurrentLabel,
                    item.Kind,
                    item.StableKey,
                    item.CanonicalData);
                if (!string.Equals(expected, item.Fingerprint, StringComparison.OrdinalIgnoreCase))
                {
                    return ValidationResult.Fail(
                        "SnapshotIntegrityFailure",
                        $"Item fingerprint mismatch for {item.Kind}:{item.StableKey}.");
                }
            }
        }

        string snapshotFingerprint = SnapshotFingerprint.ComputeSnapshotFingerprint(
            snapshot.SchemaVersion,
            snapshot.Items);
        if (!string.Equals(snapshotFingerprint, snapshot.StateFingerprint, StringComparison.OrdinalIgnoreCase))
        {
            return ValidationResult.Fail("SnapshotIntegrityFailure", "Snapshot state fingerprint mismatch.");
        }

        string? expectedIdentity = expectedRemoteIdentity
            ?? environment.Connection.ExpectedRemoteIdentity
            ?? environment.Connection.VerifiedRemoteIdentity;
        if (!string.IsNullOrWhiteSpace(expectedIdentity)
            && !string.IsNullOrWhiteSpace(snapshot.RemoteEnvironmentIdentity)
            && !string.Equals(expectedIdentity, snapshot.RemoteEnvironmentIdentity, StringComparison.Ordinal))
        {
            return ValidationResult.Fail(
                "IdentityMismatch",
                $"Snapshot remote identity '{snapshot.RemoteEnvironmentIdentity}' does not match '{expectedIdentity}'.");
        }

        return ValidationResult.Ok();
    }

    public sealed record ValidationResult(bool IsValid, string? ErrorCode, string? ErrorMessage)
    {
        public static ValidationResult Ok() => new(true, null, null);

        public static ValidationResult Fail(string code, string message) => new(false, code, message);
    }
}
