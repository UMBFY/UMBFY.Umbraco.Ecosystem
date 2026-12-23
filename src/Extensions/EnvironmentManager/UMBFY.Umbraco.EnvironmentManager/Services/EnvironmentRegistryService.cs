using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>Application service over the local environment registry and credential store.</summary>
public sealed class EnvironmentRegistryService
{
    private readonly IEnvironmentRegistry _registry;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly RemoteEndpointValidator _endpointValidator;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly IEnvironmentManagerModule _module;

    public EnvironmentRegistryService(
        IEnvironmentRegistry registry,
        IEnvironmentCredentialStore credentials,
        RemoteEndpointValidator endpointValidator,
        IUmbracoVersion umbracoVersion,
        IEnvironmentManagerModule module)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _endpointValidator = Ensure.NotNull(endpointValidator, nameof(endpointValidator));
        _umbracoVersion = Ensure.NotNull(umbracoVersion, nameof(umbracoVersion));
        _module = Ensure.NotNull(module, nameof(module));
    }

    /// <summary>
    /// Fills in what this installation already knows about itself, for the environment that is
    /// this installation.
    /// </summary>
    /// <remarks>
    /// The local environment is registered with no endpoint, so nothing ever probed it and its
    /// connection state stayed empty. Every screen then showed the one environment a new install
    /// has with "—" for its Umbraco version and "—" for when it was last checked, as though the
    /// package could not see the site it is running inside. There is nothing to probe: the version
    /// is in process.
    /// </remarks>
    public async Task<ManagedEnvironment> DescribeLocalInstanceAsync(
        ManagedEnvironment local,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(local, nameof(local));

        string version = _umbracoVersion.Version.ToString(3);
        if (local.Type != EnvironmentType.Local
            || string.Equals(local.Connection.DetectedUmbracoVersion, version, StringComparison.Ordinal))
        {
            return local;
        }

        var connection = new EnvironmentConnectionState(
            local.Connection.AuthenticationType,
            local.Connection.CredentialReference,
            local.Connection.ExpectedRemoteIdentity,
            local.Connection.VerifiedRemoteIdentity,
            ConnectionStatus.Healthy,
            lastCheckedUtc: DateTimeOffset.UtcNow,
            lastSuccessfulConnectionUtc: DateTimeOffset.UtcNow,
            detectedUmbracoVersion: version,
            detectedPackageVersion: _module.Version,
            local.Connection.DetectedProtocolVersion,
            local.Connection.LastHealthState,
            lastStatusDetail: "This installation.",
            local.Connection.DiscoveredCapabilities);

        return await _registry.UpdateConnectionStateAsync(local.Id, connection, actor: null, cancellationToken)
            .ConfigureAwait(false) ?? local;
    }

    public Task<IReadOnlyList<ManagedEnvironment>> ListAsync(CancellationToken cancellationToken = default) =>
        _registry.GetAllAsync(cancellationToken);

    public Task<ManagedEnvironment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _registry.GetByIdAsync(id, cancellationToken);

    public async Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(request, nameof(request));
        ValidateRegistration(request.Name, request.Type, request.Endpoint, request.AuthenticationType, request.ApiKey);

        string? credentialReference = null;
        if (request.AuthenticationType == AuthenticationType.ApiKey)
        {
            credentialReference = await _credentials
                .SaveApiKeyAsync(request.Id, request.ApiKey!, cancellationToken)
                .ConfigureAwait(false);
        }

        var connection = new EnvironmentConnectionState(
            request.AuthenticationType,
            credentialReference,
            request.ExpectedRemoteIdentity,
            verifiedRemoteIdentity: null,
            request.IsEnabled ? ConnectionStatus.Unknown : ConnectionStatus.Disabled,
            lastCheckedUtc: null,
            lastSuccessfulConnectionUtc: null,
            detectedUmbracoVersion: null,
            detectedPackageVersion: null,
            detectedProtocolVersion: null,
            lastHealthState: null,
            lastStatusDetail: request.Endpoint is null ? "Endpoint not configured." : "Not yet tested.",
            discoveredCapabilities: Array.Empty<string>());

        try
        {
            return await _registry.RegisterAsync(request, connection, actor, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            await _credentials.DeleteAsync(request.Id, cancellationToken).ConfigureAwait(false);
            throw;
        }
    }

    public async Task<ManagedEnvironment?> UpdateAsync(
        Guid id,
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(request, nameof(request));
        ValidateRegistration(request.Name, request.Type, request.Endpoint, request.AuthenticationType, request.ApiKey, requireApiKeyIfConfigured: false);

        ManagedEnvironment? existing = await _registry.GetByIdAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null)
        {
            return null;
        }

        bool endpointChanged = !UriEquals(existing.Endpoint, request.Endpoint);
        bool authChanged = existing.Connection.AuthenticationType != request.AuthenticationType
            || !string.IsNullOrWhiteSpace(request.ApiKey);

        string? credentialReference = existing.Connection.CredentialReference;
        if (request.AuthenticationType == AuthenticationType.ApiKey)
        {
            if (!string.IsNullOrWhiteSpace(request.ApiKey))
            {
                credentialReference = await _credentials
                    .SaveApiKeyAsync(id, request.ApiKey, cancellationToken)
                    .ConfigureAwait(false);
            }
            else if (string.IsNullOrWhiteSpace(credentialReference))
            {
                throw new ArgumentException("API key is required when authentication type is ApiKey and no credential is stored.");
            }
        }
        else
        {
            await _credentials.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
            credentialReference = null;
        }

        EnvironmentConnectionState connection = existing.Connection;
        connection = new EnvironmentConnectionState(
            request.AuthenticationType,
            credentialReference,
            request.ExpectedRemoteIdentity,
            existing.Connection.VerifiedRemoteIdentity,
            connection.Status,
            connection.LastCheckedUtc,
            connection.LastSuccessfulConnectionUtc,
            connection.DetectedUmbracoVersion,
            connection.DetectedPackageVersion,
            connection.DetectedProtocolVersion,
            connection.LastHealthState,
            connection.LastStatusDetail,
            connection.DiscoveredCapabilities);

        if (endpointChanged || authChanged)
        {
            connection = connection.InvalidateForConfigurationChange(DateTimeOffset.UtcNow);
        }

        if (!request.IsEnabled)
        {
            connection = connection.WithStatus(ConnectionStatus.Disabled, DateTimeOffset.UtcNow, "Environment registration is disabled.");
        }

        return await _registry.UpdateAsync(
                id,
                request.Name,
                request.Type,
                request.Endpoint,
                request.IsEnabled,
                connection,
                actor,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<bool> DeleteLocalRegistrationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        // Local registration only — never contacts or mutates the remote environment.
        await _credentials.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
        return await _registry.DeleteAsync(id, cancellationToken).ConfigureAwait(false);
    }

    private void ValidateRegistration(
        string name,
        EnvironmentType type,
        Uri? endpoint,
        AuthenticationType authenticationType,
        string? apiKey,
        bool requireApiKeyIfConfigured = true)
    {
        _ = Ensure.NotEmpty(name, nameof(name));
        if (!Enum.IsDefined(type))
        {
            throw new ArgumentException("Environment type is invalid.", nameof(type));
        }

        if (endpoint is not null)
        {
            EndpointValidationResult validation = _endpointValidator.Validate(endpoint);
            if (!validation.IsValid)
            {
                throw new ArgumentException(validation.Error, nameof(endpoint));
            }
        }

        if (!Enum.IsDefined(authenticationType))
        {
            throw new ArgumentException("Authentication type is unsupported.", nameof(authenticationType));
        }

        if (authenticationType == AuthenticationType.ApiKey
            && requireApiKeyIfConfigured
            && string.IsNullOrWhiteSpace(apiKey))
        {
            throw new ArgumentException("API key is required when authentication type is ApiKey.");
        }

        if (authenticationType == AuthenticationType.None && apiKey is not null)
        {
            throw new ArgumentException("API key must not be supplied when authentication type is None.");
        }
    }

    private static bool UriEquals(Uri? left, Uri? right)
    {
        if (left is null && right is null)
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        return string.Equals(left.AbsoluteUri.TrimEnd('/'), right.AbsoluteUri.TrimEnd('/'), StringComparison.OrdinalIgnoreCase);
    }
}
