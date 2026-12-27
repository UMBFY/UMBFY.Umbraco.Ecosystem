using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Remote;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Orchestrates read-only connection probes. Never mutates a remote environment.
/// </summary>
public sealed class EnvironmentConnectionService : IEnvironmentProbe
{
    private readonly IEnvironmentRegistry _registry;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IRemoteEnvironmentClient _remoteClient;
    private readonly RemoteEndpointValidator _endpointValidator;

    public EnvironmentConnectionService(
        IEnvironmentRegistry registry,
        IEnvironmentCredentialStore credentials,
        IRemoteEnvironmentClient remoteClient,
        RemoteEndpointValidator endpointValidator)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _remoteClient = Ensure.NotNull(remoteClient, nameof(remoteClient));
        _endpointValidator = Ensure.NotNull(endpointValidator, nameof(endpointValidator));
    }

    public async Task<ConnectionProbeResult> TestConnectionAsync(
        Guid environmentId,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        ManagedEnvironment? environment = await _registry.GetByIdAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);
        if (environment is null)
        {
            return new ConnectionProbeResult(ConnectionStatus.Unavailable, "Environment registration was not found.");
        }

        if (!environment.IsEnabled)
        {
            ConnectionProbeResult disabled = new(ConnectionStatus.Disabled, "Environment registration is disabled.");
            await PersistAsync(environment, disabled, actor, cancellationToken).ConfigureAwait(false);
            return disabled;
        }

        EndpointValidationResult endpoint = _endpointValidator.Validate(environment.Endpoint);
        if (!endpoint.IsValid || endpoint.Endpoint is null)
        {
            ConnectionProbeResult invalid = new(
                ConnectionStatus.NotConfigured,
                endpoint.Error ?? "Endpoint is not configured.");
            await PersistAsync(environment, invalid, actor, cancellationToken).ConfigureAwait(false);
            return invalid;
        }

        await _registry.UpdateConnectionStateAsync(
                environmentId,
                environment.Connection.WithStatus(ConnectionStatus.Checking, DateTimeOffset.UtcNow, "Connecting…"),
                actor,
                cancellationToken)
            .ConfigureAwait(false);

        string? apiKey = null;
        if (environment.Connection.AuthenticationType == AuthenticationType.ApiKey)
        {
            if (string.IsNullOrWhiteSpace(environment.Connection.CredentialReference))
            {
                ConnectionProbeResult missing = new(ConnectionStatus.NotConfigured, "API key is not configured.");
                await PersistAsync(environment, missing, actor, cancellationToken).ConfigureAwait(false);
                return missing;
            }

            apiKey = await _credentials
                .GetApiKeyAsync(environmentId, environment.Connection.CredentialReference, cancellationToken)
                .ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                ConnectionProbeResult missing = new(
                    ConnectionStatus.NotConfigured,
                    "Stored credential reference could not be resolved.");
                await PersistAsync(environment, missing, actor, cancellationToken).ConfigureAwait(false);
                return missing;
            }
        }

        var request = new RemoteConnectionRequest(
            endpoint.Endpoint,
            environment.Connection.AuthenticationType,
            apiKey);

        try
        {
            RemoteIdentityResponse identity = await _remoteClient
                .GetIdentityAsync(request, cancellationToken)
                .ConfigureAwait(false);

            ProtocolCompatibility compatibility = ProtocolVersion.Evaluate(identity.ProtocolVersion);
            if (compatibility == ProtocolCompatibility.Incompatible)
            {
                ConnectionProbeResult incompatible = new(
                    ConnectionStatus.Incompatible,
                    $"Unsupported protocol version {identity.ProtocolVersion}.",
                    new RemoteEnvironmentIdentity(identity.Identity, displayName: identity.DisplayName),
                    compatibility,
                    protocolVersion: identity.ProtocolVersion,
                    umbracoVersion: identity.UmbracoVersion,
                    packageVersion: identity.PackageVersion);
                await PersistAsync(environment, incompatible, actor, cancellationToken).ConfigureAwait(false);
                return incompatible;
            }

            var remoteIdentity = new RemoteEnvironmentIdentity(
                identity.Identity,
                Enum.TryParse<EnvironmentType>(identity.EnvironmentType, true, out var reportedType) ? reportedType : null,
                identity.DisplayName);

            if (!string.IsNullOrWhiteSpace(environment.Connection.ExpectedRemoteIdentity)
                && !remoteIdentity.Matches(environment.Connection.ExpectedRemoteIdentity))
            {
                ConnectionProbeResult mismatch = new(
                    ConnectionStatus.IdentityMismatch,
                    $"Identity mismatch. Expected: {environment.Connection.ExpectedRemoteIdentity}. Detected: {remoteIdentity.Value}.",
                    remoteIdentity,
                    compatibility,
                    umbracoVersion: identity.UmbracoVersion,
                    packageVersion: identity.PackageVersion,
                    protocolVersion: identity.ProtocolVersion);
                await PersistAsync(environment, mismatch, actor, cancellationToken, updateVerifiedIdentity: false)
                    .ConfigureAwait(false);
                return mismatch;
            }

            if (!string.IsNullOrWhiteSpace(environment.Connection.VerifiedRemoteIdentity)
                && !remoteIdentity.Matches(environment.Connection.VerifiedRemoteIdentity))
            {
                ConnectionProbeResult mismatch = new(
                    ConnectionStatus.IdentityMismatch,
                    $"Identity mismatch. Expected: {environment.Connection.VerifiedRemoteIdentity}. Detected: {remoteIdentity.Value}.",
                    remoteIdentity,
                    compatibility,
                    umbracoVersion: identity.UmbracoVersion,
                    packageVersion: identity.PackageVersion,
                    protocolVersion: identity.ProtocolVersion);
                await PersistAsync(environment, mismatch, actor, cancellationToken, updateVerifiedIdentity: false)
                    .ConfigureAwait(false);
                return mismatch;
            }

            ManagedEnvironment? identityOwner = await _registry
                .GetByVerifiedRemoteIdentityAsync(remoteIdentity.Value, cancellationToken)
                .ConfigureAwait(false);
            if (identityOwner is not null && identityOwner.Id != environment.Id)
            {
                ConnectionProbeResult duplicate = new(
                    ConnectionStatus.IdentityMismatch,
                    $"Remote identity '{remoteIdentity.Value}' is already linked to another local registration.",
                    remoteIdentity,
                    compatibility);
                await PersistAsync(environment, duplicate, actor, cancellationToken, updateVerifiedIdentity: false)
                    .ConfigureAwait(false);
                return duplicate;
            }

            EnvironmentHealthReport health = await _remoteClient
                .GetHealthAsync(request, cancellationToken)
                .ConfigureAwait(false);
            RemoteCapabilitiesResponse capabilities = await _remoteClient
                .GetCapabilitiesAsync(request, cancellationToken)
                .ConfigureAwait(false);

            ConnectionStatus status = health.Overall switch
            {
                HealthState.Healthy => ConnectionStatus.Healthy,
                HealthState.Degraded => ConnectionStatus.Degraded,
                HealthState.Unhealthy => ConnectionStatus.Unavailable,
                _ => ConnectionStatus.Unknown,
            };

            ConnectionProbeResult success = new(
                status,
                status == ConnectionStatus.Healthy
                    ? "Identity verified; health checked; capabilities discovered."
                    : $"Identity verified; remote health is {health.Overall}.",
                remoteIdentity,
                compatibility,
                health,
                capabilities.Capabilities,
                identity.UmbracoVersion,
                identity.PackageVersion,
                identity.ProtocolVersion);

            await PersistAsync(environment, success, actor, cancellationToken, updateVerifiedIdentity: true)
                .ConfigureAwait(false);
            return success;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (RemoteEnvironmentClientException ex)
        {
            ConnectionProbeResult failure = new(ex.Status, ex.Message);
            await PersistAsync(environment, failure, actor, cancellationToken).ConfigureAwait(false);
            return failure;
        }
        catch (Exception ex)
        {
            ConnectionProbeResult failure = new(ConnectionStatus.Unavailable, "Remote unavailable.", null);
            await PersistAsync(
                    environment,
                    new ConnectionProbeResult(ConnectionStatus.Unavailable, $"Remote unavailable: {ex.GetType().Name}."),
                    actor,
                    cancellationToken)
                .ConfigureAwait(false);
            return failure;
        }
    }

    private async Task PersistAsync(
        ManagedEnvironment environment,
        ConnectionProbeResult probe,
        string? actor,
        CancellationToken cancellationToken,
        bool updateVerifiedIdentity = false)
    {
        string? verified = environment.Connection.VerifiedRemoteIdentity;
        if (updateVerifiedIdentity && probe.RemoteIdentity is not null && probe.IsSuccessful)
        {
            verified = probe.RemoteIdentity.Value;
        }

        DateTimeOffset? lastSuccess = environment.Connection.LastSuccessfulConnectionUtc;
        if (probe.IsSuccessful)
        {
            lastSuccess = probe.CheckedUtc;
        }

        var connection = new EnvironmentConnectionState(
            environment.Connection.AuthenticationType,
            environment.Connection.CredentialReference,
            environment.Connection.ExpectedRemoteIdentity,
            verified,
            probe.Status,
            probe.CheckedUtc,
            lastSuccess,
            probe.UmbracoVersion ?? environment.Connection.DetectedUmbracoVersion,
            probe.PackageVersion ?? environment.Connection.DetectedPackageVersion,
            probe.ProtocolVersion ?? environment.Connection.DetectedProtocolVersion,
            probe.Health?.Overall,
            probe.Detail,
            probe.Capabilities.Count > 0 ? probe.Capabilities : environment.Connection.DiscoveredCapabilities);

        await _registry.UpdateConnectionStateAsync(environment.Id, connection, actor, cancellationToken)
            .ConfigureAwait(false);
    }
}
