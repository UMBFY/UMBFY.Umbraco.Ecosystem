using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Ai.Connections;

public sealed class AiConnectionService : IAiConnectionService
{
    public static class PolicyReason
    {
        public const string ProviderMissing = "ProviderMissing";
        public const string ConnectionDisabled = "ConnectionDisabled";
        public const string SiteScopeMismatch = "SiteScopeMismatch";
        public const string EgressBlocked = "EgressBlocked";
        public const string ConsentRequired = "ConsentRequired";
        public const string KeyRingUnavailable = "KeyRingUnavailable";
        public const string CredentialMissing = "CredentialMissing";
        public const string CredentialUnreadable = "CredentialUnreadable";
        public const string CapabilityMissing = "CapabilityMissing";
        public const string ConnectorDisabled = "ConnectorDisabled";
        public const string ModelNotAllowed = "ModelNotAllowed";
    }

    private const int MaxModels = 1000;

    private const string ConnectorOff = "This AI connector is switched off.";

    private static readonly JsonSerializerOptions SettingsJsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAiConnectionStore _store;
    private readonly IAiRoutingStore _routing;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiCredentialProtector _protector;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly AiOutboundEndpointValidator _endpoints;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IContentStudioAccessService _access;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly ILogger<AiConnectionService> _logger;
    private readonly IContentStudioPlan? _plan;

    public AiConnectionService(
        IAiConnectionStore store,
        IAiRoutingStore routing,
        IContentStudioAiProviderRegistry providers,
        IAiCredentialProtector protector,
        IAiKeyRingHealthService keyRing,
        AiOutboundEndpointValidator endpoints,
        IAiTransmissionConsentService consent,
        IContentStudioAccessService access,
        IOptionsMonitor<ContentStudioAiOptions> options,
        ILogger<AiConnectionService> logger,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _routing = routing ?? throw new ArgumentNullException(nameof(routing));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        _endpoints = endpoints ?? throw new ArgumentNullException(nameof(endpoints));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<AiConnectionView>> ListAsync(CancellationToken cancellationToken = default)
    {
        await ReconcileProviderAvailabilityAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<AiConnectionDto> rows = await _store.ListConnectionsAsync(cancellationToken).ConfigureAwait(false);
        AiKeyRingHealth health = await _keyRing.CheckAsync(cancellationToken).ConfigureAwait(false);
        var views = new List<AiConnectionView>(rows.Count);
        foreach (AiConnectionDto row in rows)
            views.Add(await ToViewAsync(row, health, cancellationToken).ConfigureAwait(false));
        return views;
    }

    public async Task<IReadOnlyList<AiConnectionView>> ListAuthorizedAsync(IUser user, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        IReadOnlyList<AiConnectionView> all = await ListAsync(cancellationToken).ConfigureAwait(false);
        var visible = new List<AiConnectionView>(all.Count);
        foreach (AiConnectionView view in all)
        {
            if (IsPersonalOAuthOwnedByAnother(view, user.Key))
                continue;

            if (view.SiteScopeKey == ContentStudioPersistenceConstants.InstallationWideSentinel
                || await _access.CanBrowseAsync(user, view.SiteScopeKey, cancellationToken).ConfigureAwait(false))
            {
                visible.Add(view);
            }
        }

        return visible;
    }

    public async Task<AiConnectionView?> GetAsync(Guid id, Guid? actingUserKey = null, CancellationToken cancellationToken = default)
    {
        AiConnectionDto? row = await _store.GetConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        if (row is null)
            return null;

        if (actingUserKey is Guid actor)
            EnsurePersonalOAuthActor(row, actor);

        AiKeyRingHealth health = await _keyRing.CheckAsync(cancellationToken).ConfigureAwait(false);
        return await ToViewAsync(row, health, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AiConnectionView> CreateAsync(
        AiConnectionWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string providerId = request.ProviderId?.Trim() ?? string.Empty;
        if (providerId.Length == 0)
            throw new AiConnectionValidationException("ProviderId is required.");
        AiProviderDescriptor descriptor = RequireInstalledDescriptor(providerId);

        ValidatedSettings settings = Validate(request, descriptor);
        if (await _store.FindConnectionByNameAsync(request.SiteScopeKey, settings.DisplayName, cancellationToken)
                .ConfigureAwait(false) is not null)
        {
            throw new AiConnectionValidationException($"A connection named '{settings.DisplayName}' already exists.");
        }

        if (request.Enabled)
            await EnsureOneMoreAsync(Guid.Empty, cancellationToken).ConfigureAwait(false);

        string? allowedModels = AiConnectionModelList.Write(request.AllowedModels, request.AllowedPictureModels);
        DateTime now = DateTime.UtcNow;
        var connection = new AiConnectionDto
        {
            Id = Guid.NewGuid(),
            SiteScopeKey = request.SiteScopeKey,
            ProviderId = descriptor.ProviderId,
            DisplayName = settings.DisplayName,
            Enabled = request.Enabled,
            EndpointHost = settings.EndpointHost,
            EndpointBaseUrl = settings.EndpointBaseUrl,
            ModelId = settings.ModelId,
            AuthenticationMode = settings.Mode.ToString(),
            SettingsJson = settings.SettingsJson,
            AllowedModelsJson = allowedModels,
            ProviderIdentityFingerprint = IdentityFingerprint(descriptor.ProviderId, settings.EndpointUri, settings.Mode),
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = actorKey,
            UpdatedUtc = now,
            UpdatedBy = actorKey,
        };

        AiCredentialDto? credential = null;
        if (!string.IsNullOrEmpty(request.Secret))
        {
            if (!RequiresStoredSecret(settings.Mode))
                throw new AiConnectionValidationException($"Authentication mode '{settings.Mode}' does not take a secret.");
            credential = await ProtectAsync(connection.Id, settings.Mode, request.Secret, actorKey, now, cancellationToken)
                .ConfigureAwait(false);
            connection.CredentialId = credential.Id;
        }

        connection.Status = PersistedStatus(connection, installed: true, hasCredential: credential is not null);
        await _store.InsertConnectionAsync(
                connection,
                credential,
                Audit(AiConnectionAuditAction.Create, connection, actorKey, now,
                    $"mode={connection.AuthenticationMode};host={connection.EndpointHost};credential={(credential is null ? "none" : "configured")}"),
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetAsync(connection.Id, cancellationToken: cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AiConnectionView> UpdateAsync(
        Guid id,
        AiConnectionWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ExpectedRevision is null)
            throw new AiConnectionValidationException("ExpectedRevision is required for updates.");
        if (!string.IsNullOrEmpty(request.Secret))
            throw new AiConnectionValidationException("Credentials are replaced through the credential endpoint only.");

        AiConnectionDto existing = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(existing, actorKey);
        if (!string.IsNullOrWhiteSpace(request.ProviderId)
            && !string.Equals(request.ProviderId.Trim(), existing.ProviderId, StringComparison.OrdinalIgnoreCase))
        {
            throw new AiConnectionValidationException("The provider of a connection cannot be changed. Create a new connection instead.");
        }

        AiProviderDescriptor descriptor = RequireInstalledDescriptor(existing.ProviderId);
        bool existingIsOAuth = ParseStoredMode(existing.AuthenticationMode) == AiAuthenticationMode.OAuthAuthorizationCodePkce;
        if (existingIsOAuth)
            RejectClientSuppliedOAuthSettings(request.Settings);

        // Existing OAuth connections may keep their foundation mode on update; new OAuth creates still go through the OAuth begin/complete flow.
        ValidatedSettings settings = Validate(
            request,
            descriptor,
            allowExistingOAuthMode: existingIsOAuth);

        if (!string.Equals(settings.Mode.ToString(), existing.AuthenticationMode, StringComparison.Ordinal))
        {
            if (existingIsOAuth
                || settings.Mode == AiAuthenticationMode.OAuthAuthorizationCodePkce)
            {
                throw new AiConnectionValidationException(
                    "OAuth authentication mode cannot be changed through the generic connection API.");
            }

            if (existing.CredentialId is not null)
            {
                throw new AiConnectionValidationException(
                    "Delete the stored credential before changing the authentication mode.");
            }
        }

        AiConnectionDto? sameName = await _store
            .FindConnectionByNameAsync(request.SiteScopeKey, settings.DisplayName, cancellationToken)
            .ConfigureAwait(false);
        if (sameName is not null && sameName.Id != existing.Id)
            throw new AiConnectionValidationException($"A connection named '{settings.DisplayName}' already exists.");

        string fingerprint = IdentityFingerprint(existing.ProviderId, settings.EndpointUri, settings.Mode);
        string? invalidate = null;
        if (!string.Equals(fingerprint, existing.ProviderIdentityFingerprint, StringComparison.Ordinal))
            invalidate = AiConsentInvalidationReason.ProviderIdentityChanged;
        else if (request.SiteScopeKey != existing.SiteScopeKey)
            invalidate = AiConsentInvalidationReason.SiteScopeChanged;

        string? allowedModels = AiConnectionModelList.Write(
            request.AllowedModels ?? AiConnectionModelList.Text(existing).Where(m => m != existing.ModelId),
            request.AllowedPictureModels ?? AiConnectionModelList.Picture(existing).Skip(1));

        int expected = request.ExpectedRevision.Value;
        DateTime now = DateTime.UtcNow;
        existing.AllowedModelsJson = allowedModels;
        existing.SiteScopeKey = request.SiteScopeKey;
        existing.DisplayName = settings.DisplayName;
        if (request.Enabled && !existing.Enabled)
            await EnsureOneMoreAsync(id, cancellationToken).ConfigureAwait(false);
        existing.Enabled = request.Enabled;
        existing.EndpointHost = settings.EndpointHost;
        existing.EndpointBaseUrl = settings.EndpointBaseUrl;
        existing.ModelId = settings.ModelId;
        existing.AuthenticationMode = settings.Mode.ToString();
        // OAuth client/token/revocation endpoints are server-owned; never replace them from a browser write.
        existing.SettingsJson = existingIsOAuth
            ? MergePreservingOAuthSettings(existing.SettingsJson, settings.SettingsJson)
            : settings.SettingsJson;
        existing.ProviderIdentityFingerprint = fingerprint;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = now;
        existing.UpdatedBy = actorKey;
        existing.Status = PersistedStatus(existing, installed: true, hasCredential: existing.CredentialId is not null);

        bool updated = await _store.UpdateConnectionAsync(
                existing,
                expected,
                Audit(AiConnectionAuditAction.Update, existing, actorKey, now,
                    $"mode={existing.AuthenticationMode};host={existing.EndpointHost};consent={(invalidate ?? "kept")}"),
                invalidate,
                cancellationToken)
            .ConfigureAwait(false);
        if (!updated)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await GetAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false))!;
    }

    /// <summary>The plan can limit how many connections are switched on.</summary>
    private async Task EnsureOneMoreAsync(Guid id, CancellationToken cancellationToken)
    {
        if (_plan is null)
            return;
        int others = (await _store.ListConnectionsAsync(cancellationToken).ConfigureAwait(false)).Count(c => c.Enabled && c.Id != id);
        await _plan.EnsureConnectionsAsync(others + 1, adding: true, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AiConnectionView> SetEnabledAsync(
        Guid id,
        bool enabled,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        AiConnectionDto existing = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(existing, actorKey);
        bool installed = _providers.FindProvider(existing.ProviderId) is not null;
        if (enabled && !installed)
            throw new AiConnectionPolicyException(
                PolicyReason.ProviderMissing,
                "The provider package for this connection is not installed.");
        if (enabled && !existing.Enabled)
            await EnsureOneMoreAsync(id, cancellationToken).ConfigureAwait(false);

        DateTime now = DateTime.UtcNow;
        existing.Enabled = enabled;
        existing.Revision = expectedRevision + 1;
        existing.UpdatedUtc = now;
        existing.UpdatedBy = actorKey;
        existing.Status = PersistedStatus(existing, installed, existing.CredentialId is not null);

        bool updated = await _store.UpdateConnectionAsync(
                existing,
                expectedRevision,
                Audit(enabled ? AiConnectionAuditAction.Enable : AiConnectionAuditAction.Disable, existing, actorKey, now, null),
                invalidateConsentReason: null,
                cancellationToken)
            .ConfigureAwait(false);
        if (!updated)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await GetAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AiConnectionView> ReplaceCredentialAsync(
        Guid id,
        AiCredentialWriteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ExpectedRevision is null)
            throw new AiConnectionValidationException("ExpectedRevision is required.");

        AiConnectionDto existing = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(existing, actorKey);
        AiAuthenticationMode mode = ParseStoredMode(existing.AuthenticationMode);
        if (mode == AiAuthenticationMode.OAuthAuthorizationCodePkce)
            throw new AiConnectionValidationException("OAuth credentials are managed through the OAuth authorization flow.");
        if (!RequiresStoredSecret(mode))
            throw new AiConnectionValidationException($"Authentication mode '{mode}' does not take a secret.");

        DateTime now = DateTime.UtcNow;
        AiCredentialDto credential = await ProtectAsync(existing.Id, mode, request.Secret, actorKey, now, cancellationToken)
            .ConfigureAwait(false);

        int expected = request.ExpectedRevision.Value;
        existing.Revision = expected + 1;
        existing.UpdatedUtc = now;
        existing.UpdatedBy = actorKey;
        existing.CredentialId = credential.Id;
        existing.Status = PersistedStatus(existing, _providers.FindProvider(existing.ProviderId) is not null, hasCredential: true);

        bool replaced = await _store.ReplaceCredentialAsync(
                existing,
                expected,
                credential,
                Audit(AiConnectionAuditAction.CredentialReplace, existing, actorKey, now,
                    $"materialKind={credential.MaterialKind};keyRing={credential.KeyRingFingerprint}"),
                AiConsentInvalidationReason.CredentialReplaced,
                cancellationToken)
            .ConfigureAwait(false);
        if (!replaced)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await GetAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AiConnectionView> DeleteCredentialAsync(
        Guid id,
        int expectedRevision,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        AiConnectionDto existing = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(existing, actorKey);
        DateTime now = DateTime.UtcNow;
        existing.Revision = expectedRevision + 1;
        existing.UpdatedUtc = now;
        existing.UpdatedBy = actorKey;
        existing.CredentialId = null;
        existing.Enabled = false;
        existing.Status = PersistedStatus(existing, _providers.FindProvider(existing.ProviderId) is not null, hasCredential: false);

        bool deleted = await _store.DeleteCredentialAsync(
                existing,
                expectedRevision,
                Audit(AiConnectionAuditAction.CredentialDelete, existing, actorKey, now, "connection disabled"),
                AiConsentInvalidationReason.CredentialRemoved,
                cancellationToken)
            .ConfigureAwait(false);
        if (!deleted)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await GetAsync(id, cancellationToken: cancellationToken).ConfigureAwait(false))!;
    }

    public async Task DeleteAsync(Guid id, int expectedRevision, Guid actorKey, CancellationToken cancellationToken = default)
    {
        AiConnectionDto existing = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(existing, actorKey);
        bool deleted = await _store.DeleteConnectionAsync(
                id,
                expectedRevision,
                Audit(AiConnectionAuditAction.Delete, existing, actorKey, DateTime.UtcNow,
                    $"name={existing.DisplayName};credential={(existing.CredentialId is null ? "none" : "deleted")}"),
                cancellationToken)
            .ConfigureAwait(false);
        if (!deleted)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");
    }

    public async Task<int> ReconcileProviderAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<AiConnectionDto> rows = await _store.ListConnectionsAsync(cancellationToken).ConfigureAwait(false);
        int changed = 0;
        foreach (AiConnectionDto row in rows)
        {
            bool installed = _providers.FindProvider(row.ProviderId) is not null;
            bool markedMissing = string.Equals(row.Status, AiConnectionStatus.UnavailableMissingProvider, StringComparison.Ordinal);
            if (installed == !markedMissing)
                continue;

            string status = PersistedStatus(row, installed, row.CredentialId is not null);
            await _store.SetConnectionStatusAsync(
                    row.Id,
                    status,
                    installed
                        ? null
                        : Audit(AiConnectionAuditAction.ProviderMissing, row, Guid.Empty, DateTime.UtcNow, "provider package not installed"),
                    cancellationToken)
                .ConfigureAwait(false);
            changed++;
        }

        return changed;
    }

    public async Task<AiResolvedConnection> ResolveForOutboundAsync(
        Guid id,
        AiOutboundPurpose purpose,
        Guid siteRootKey,
        Guid? actingUserKey = null,
        AiModelUse? model = null,
        CancellationToken cancellationToken = default)
    {
        AiConnectionDto connection = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActorForOutbound(connection, actingUserKey);

        if (_providers.FindProvider(connection.ProviderId) is null)
        {
            await ReconcileProviderAvailabilityAsync(cancellationToken).ConfigureAwait(false);
            throw new AiConnectionPolicyException(
                PolicyReason.ProviderMissing,
                "The provider package for this connection is not installed. Content Studio never switches to another provider.");
        }

        // Setup may persist disabled connections until verification completes. Allow authentication
        // verification and model discovery while disabled; never allow content transmission.
        if (!connection.Enabled
            && purpose is not (AiOutboundPurpose.ConnectionTest or AiOutboundPurpose.ModelDiscovery))
        {
            throw new AiConnectionPolicyException(PolicyReason.ConnectionDisabled, "The connection is disabled.");
        }

        if (purpose == AiOutboundPurpose.ContentTransmission
            && (await _routing.ListDisabledConnectorsAsync(cancellationToken).ConfigureAwait(false)).Contains(connection.ProviderId))
        {
            throw new AiConnectionPolicyException(PolicyReason.ConnectorDisabled, ConnectorOff);
        }

        connection = AiConnectionModelList.Select(connection, model)
            ?? throw new AiConnectionPolicyException(
                PolicyReason.ModelNotAllowed,
                "The AI connection does not allow this model any more. Start again with another model.");

        if (connection.SiteScopeKey != ContentStudioPersistenceConstants.InstallationWideSentinel
            && connection.SiteScopeKey != siteRootKey)
        {
            throw new AiConnectionPolicyException(PolicyReason.SiteScopeMismatch, "The connection is limited to another site.");
        }

        AiEndpointValidationResult endpoint = _endpoints.ValidateEndpoint(connection.EndpointBaseUrl);
        if (!endpoint.IsValid)
            throw new AiConnectionPolicyException(PolicyReason.EgressBlocked, endpoint.Error ?? "The endpoint is blocked by policy.");

        if (purpose == AiOutboundPurpose.ContentTransmission
            && !await _consent.HasValidConsentAsync(connection.Id, siteRootKey, cancellationToken).ConfigureAwait(false))
        {
            throw new AiConnectionPolicyException(
                PolicyReason.ConsentRequired,
                "Transmission consent has not been recorded for this connection and site.");
        }

        AiAuthenticationMode mode = ParseStoredMode(connection.AuthenticationMode);
        AiProviderDescriptor? descriptor = _providers.GetAvailableProviders()
            .FirstOrDefault(d => string.Equals(d.ProviderId, connection.ProviderId, StringComparison.OrdinalIgnoreCase));
        AiProviderCapabilities capabilities = descriptor?.Capabilities
            ?? new AiProviderCapabilities(false, false, AiStructuredOutputMode.Unsupported, false, false, false, false, false, false, false);

        AiCredentialMaterial? material = null;
        if (RequiresStoredSecret(mode))
            material = await UnprotectAsync(connection, cancellationToken).ConfigureAwait(false);
        else if (mode == AiAuthenticationMode.TrustedLocalEndpoint)
            material = new AiTrustedLocalEndpointCredential(connection.EndpointBaseUrl);

        if (material is AiOAuthCredentialMaterial oauthMaterial)
        {
            if (!AiOAuthConnectionPolicy.IsOAuthUsableForOutbound(oauthMaterial, purpose))
            {
                throw new AiConnectionPolicyException(
                    PolicyReason.CapabilityMissing,
                    "The OAuth connection is not authorized for this operation.");
            }

            if (purpose == AiOutboundPurpose.ContentTransmission
                && !AiOAuthConnectionPolicy.CanUseForUnattendedInference(mode, capabilities, oauthMaterial))
            {
                throw new AiConnectionPolicyException(
                    PolicyReason.CapabilityMissing,
                    "OAuth connections cannot be used for unattended generation on this provider.");
            }
        }

        string? legacyCredential = material switch
        {
            AiApiKeyCredential key => key.Value,
            AiBearerTokenCredential bearer => bearer.Value,
            AiOAuthCredentialMaterial oauth => oauth.AccessToken,
            _ => null,
        };

        return new AiResolvedConnection(
            connection.Id.ToString("D", CultureInfo.InvariantCulture),
            connection.ProviderId,
            connection.EndpointBaseUrl,
            string.IsNullOrEmpty(connection.ModelId) ? null : connection.ModelId,
            ParseSettings(connection.SettingsJson),
            legacyCredential,
            material);
    }

    public async Task<AiConnectionTestResult> TestAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default)
    {
        AiConnectionDto connection = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(connection, actorKey);
        if (_providers.FindProvider(connection.ProviderId) is not IAiConnectionTester tester)
        {
            throw _providers.FindProvider(connection.ProviderId) is null
                ? new AiConnectionPolicyException(PolicyReason.ProviderMissing, "The provider package for this connection is not installed.")
                : new AiConnectionPolicyException(PolicyReason.CapabilityMissing, "The provider does not support connection testing.");
        }

        AiResolvedConnection resolved = await ResolveForOutboundAsync(
                id, AiOutboundPurpose.ConnectionTest, connection.SiteScopeKey, actorKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        bool healthy;
        string? message;
        string? errorKind;
        using (var timeout = CreateTimeout(cancellationToken))
        {
            try
            {
                AiProviderHealthResult result = await tester.TestConnectionAsync(resolved, timeout.Token).ConfigureAwait(false);
                healthy = result.Healthy;
                message = AiErrorSanitizer.Sanitize(result.Message, resolved.Credential);
                errorKind = result.ErrorKind?.ToString();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                (healthy, message, errorKind) = (false, "The provider did not respond in time.", nameof(AiProviderErrorKind.Timeout));
            }
            catch (AiEgressBlockedException ex)
            {
                (healthy, message, errorKind) = (false, AiErrorSanitizer.Sanitize(ex.Message, resolved.Credential), nameof(AiProviderErrorKind.Configuration));
            }
            catch (AiOutboundRequestException ex)
            {
                (healthy, message, errorKind) = (false, AiErrorSanitizer.Sanitize(ex.Message, resolved.Credential), ex.Kind.ToString());
            }
            catch (AiProviderException ex)
            {
                (healthy, message, errorKind) = (false, AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage, resolved.Credential), ex.Error.Kind.ToString());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning("Content Studio AI connection test threw {ExceptionType} for provider {ProviderId}.", ex.GetType().Name, connection.ProviderId);
                (healthy, message, errorKind) = (false, "The provider connection test failed.", nameof(AiProviderErrorKind.Unknown));
            }
        }

        DateTime now = DateTime.UtcNow;
        await _store.AppendAuditAsync(
                Audit(AiConnectionAuditAction.Test, connection, actorKey, now, healthy ? "healthy" : $"error={errorKind ?? "Unknown"}"),
                cancellationToken)
            .ConfigureAwait(false);
        return new AiConnectionTestResult(connection.Id, healthy, message, errorKind, now);
    }

    public async Task<AiModelDiscoveryResult> DiscoverModelsAsync(Guid id, Guid actorKey, CancellationToken cancellationToken = default)
    {
        AiConnectionDto connection = await RequireConnectionAsync(id, cancellationToken).ConfigureAwait(false);
        EnsurePersonalOAuthActor(connection, actorKey);
        if (_providers.FindProvider(connection.ProviderId) is not IAiModelCatalog catalog)
        {
            throw _providers.FindProvider(connection.ProviderId) is null
                ? new AiConnectionPolicyException(PolicyReason.ProviderMissing, "The provider package for this connection is not installed.")
                : new AiConnectionPolicyException(PolicyReason.CapabilityMissing, "The provider does not support model listing.");
        }

        AiResolvedConnection resolved = await ResolveForOutboundAsync(
                id, AiOutboundPurpose.ModelDiscovery, connection.SiteScopeKey, actorKey, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AiModelDescriptor> models = [];
        string? message = null;
        string? errorKind = null;
        using (var timeout = CreateTimeout(cancellationToken))
        {
            try
            {
                IReadOnlyList<AiModelDescriptor> listed = await catalog.ListModelsAsync(resolved, timeout.Token).ConfigureAwait(false);
                models = (listed ?? [])
                    .Where(m => m is not null && !string.IsNullOrWhiteSpace(m.ModelId))
                    .Take(MaxModels)
                    .Select(m => new AiModelDescriptor(
                        Cap(m.ModelId, ContentStudioAiConstants.MaxModelIdLength),
                        Cap(AiErrorSanitizer.Sanitize(m.DisplayName, resolved.Credential), 255),
                        (m.CapabilityTags ?? []).Take(16).Select(t => Cap(t, 64)).ToArray())
                    {
                        Billing = m.Billing,
                        Price = m.Price is { InputPerMillion: >= 0, OutputPerMillion: >= 0 } price
                            ? price with { Currency = Cap(price.Currency, 3) }
                            : null,
                    })
                    .ToArray();
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                (message, errorKind) = ("The provider did not respond in time.", nameof(AiProviderErrorKind.Timeout));
            }
            catch (AiEgressBlockedException ex)
            {
                (message, errorKind) = (AiErrorSanitizer.Sanitize(ex.Message, resolved.Credential), nameof(AiProviderErrorKind.Configuration));
            }
            catch (AiOutboundRequestException ex)
            {
                (message, errorKind) = (AiErrorSanitizer.Sanitize(ex.Message, resolved.Credential), ex.Kind.ToString());
            }
            catch (AiProviderException ex)
            {
                (message, errorKind) = (AiErrorSanitizer.Sanitize(ex.Error.SanitizedMessage, resolved.Credential), ex.Error.Kind.ToString());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning("Content Studio AI model discovery threw {ExceptionType} for provider {ProviderId}.", ex.GetType().Name, connection.ProviderId);
                (message, errorKind) = ("Model discovery failed.", nameof(AiProviderErrorKind.Unknown));
            }
        }

        await _store.AppendAuditAsync(
                Audit(AiConnectionAuditAction.DiscoverModels, connection, actorKey, DateTime.UtcNow,
                    errorKind is null ? $"models={models.Count}" : $"error={errorKind}"),
                cancellationToken)
            .ConfigureAwait(false);
        return new AiModelDiscoveryResult(connection.Id, models, message, errorKind);
    }

    internal static bool RequiresStoredSecret(AiAuthenticationMode mode) =>
        mode is AiAuthenticationMode.ApiKeyHeader
            or AiAuthenticationMode.BearerToken
            or AiAuthenticationMode.OAuthAuthorizationCodePkce;

    internal static string IdentityFingerprint(string providerId, Uri endpoint, AiAuthenticationMode mode)
    {
        string input = string.Create(
            CultureInfo.InvariantCulture,
            $"{providerId.ToLowerInvariant()}|{endpoint.Scheme}|{AiOutboundEndpointValidator.NormalizeHost(endpoint.IdnHost)}|{endpoint.Port}|{mode}");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)))[..32].ToLowerInvariant();
    }

    private async Task<AiCredentialDto> ProtectAsync(
        Guid connectionId,
        AiAuthenticationMode mode,
        string? secret,
        Guid actorKey,
        DateTime now,
        CancellationToken cancellationToken)
    {
        string value = ValidateSecret(secret);
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException ex)
        {
            throw new AiConnectionPolicyException(PolicyReason.KeyRingUnavailable, ex.Message);
        }

        AiCredentialMaterial material = mode switch
        {
            AiAuthenticationMode.ApiKeyHeader => new AiApiKeyCredential(value),
            AiAuthenticationMode.BearerToken => new AiBearerTokenCredential(value),
            _ => throw new AiConnectionValidationException($"Authentication mode '{mode}' does not take a secret."),
        };

        Guid credentialId = Guid.NewGuid();
        ProtectedAiCredential protectedCredential;
        try
        {
            protectedCredential = _protector.Protect(credentialId, material);
        }
        catch (AiCredentialProtectionException ex)
        {
            throw new AiConnectionPolicyException(PolicyReason.KeyRingUnavailable, ex.Message);
        }

        return new AiCredentialDto
        {
            Id = credentialId,
            ConnectionId = connectionId,
            ProtectedPayload = protectedCredential.ProtectedPayload,
            ProtectionPurpose = protectedCredential.ProtectionPurpose,
            KeyRingFingerprint = protectedCredential.KeyRingFingerprint,
            MaterialKind = protectedCredential.MaterialKind,
            CreatedUtc = now,
            CreatedBy = actorKey,
            RotatedUtc = now,
            RotatedBy = actorKey,
            Revision = 1,
        };
    }

    private async Task<AiCredentialMaterial> UnprotectAsync(AiConnectionDto connection, CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException ex)
        {
            throw new AiConnectionPolicyException(PolicyReason.KeyRingUnavailable, ex.Message);
        }

        AiCredentialDto credential = await _store.GetCredentialForConnectionAsync(connection.Id, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new AiConnectionPolicyException(PolicyReason.CredentialMissing, "No credential is configured for this connection.");

        try
        {
            AiCredentialMaterial material = _protector.Unprotect(credential.Id, credential.ProtectedPayload);
            if (string.Equals(connection.Status, AiConnectionStatus.UnavailableCredentialUnreadable, StringComparison.Ordinal))
            {
                await _store.SetConnectionStatusAsync(
                        connection.Id,
                        PersistedStatus(connection, installed: true, hasCredential: true),
                        audit: null,
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            return material;
        }
        catch (AiCredentialProtectionException)
        {
            await _store.SetConnectionStatusAsync(
                    connection.Id,
                    AiConnectionStatus.UnavailableCredentialUnreadable,
                    Audit(AiConnectionAuditAction.CredentialUnreadable, connection, Guid.Empty, DateTime.UtcNow,
                        $"keyRing={credential.KeyRingFingerprint}"),
                    cancellationToken)
                .ConfigureAwait(false);
            throw new AiConnectionPolicyException(
                PolicyReason.CredentialUnreadable,
                "The stored credential cannot be read on this server. Check the Data Protection key ring, then replace the credential.");
        }
    }

    private async Task<AiConnectionView> ToViewAsync(AiConnectionDto dto, AiKeyRingHealth health, CancellationToken cancellationToken)
    {
        AiProviderDescriptor? descriptor = _providers.GetAvailableProviders()
            .FirstOrDefault(d => string.Equals(d.ProviderId, dto.ProviderId, StringComparison.OrdinalIgnoreCase));
        bool installed = descriptor is not null && _providers.FindProvider(dto.ProviderId) is not null;
        AiAuthenticationMode mode = ParseStoredMode(dto.AuthenticationMode);
        AiCredentialDto? credential = RequiresStoredSecret(mode)
            ? await _store.GetCredentialForConnectionAsync(dto.Id, cancellationToken).ConfigureAwait(false)
            : null;

        string? oauthStatus = null;
        bool? planUsageAuthorized = null;
        if (mode == AiAuthenticationMode.OAuthAuthorizationCodePkce && credential is not null && health.CredentialOperationsAllowed)
        {
            try
            {
                if (_protector.Unprotect(credential.Id, credential.ProtectedPayload) is AiOAuthCredentialMaterial oauth)
                {
                    oauthStatus = oauth.Status.ToString();
                    planUsageAuthorized = oauth.PlanUsageAuthorized;
                }
            }
            catch (AiCredentialProtectionException)
            {
                // View falls back to unreadable credential state below.
            }
        }

        string credentialState;
        if (!RequiresStoredSecret(mode))
            credentialState = AiCredentialState.NotRequired;
        else if (credential is null)
            credentialState = AiCredentialState.NotConfigured;
        else if (!health.CredentialOperationsAllowed
                 || string.Equals(dto.Status, AiConnectionStatus.UnavailableCredentialUnreadable, StringComparison.Ordinal))
            credentialState = AiCredentialState.Unreadable;
        else
            credentialState = AiCredentialState.Configured;

        AiEndpointValidationResult endpoint = _endpoints.ValidateEndpoint(dto.EndpointBaseUrl);
        bool connectorOff = installed && dto.Enabled
            && (await _routing.ListDisabledConnectorsAsync(cancellationToken).ConfigureAwait(false)).Contains(dto.ProviderId);
        (string status, string? reason) = connectorOff ? (AiConnectionStatus.Disabled, ConnectorOff) : (installed, dto.Enabled, credentialState, endpoint.IsValid) switch
        {
            (false, _, _, _) => (AiConnectionStatus.UnavailableMissingProvider,
                "The provider package is not installed. Reinstall it or delete this connection."),
            (_, false, _, _) => (AiConnectionStatus.Disabled, (string?)null),
            (_, _, AiCredentialState.Unreadable, _) => (AiConnectionStatus.UnavailableCredentialUnreadable,
                health.CredentialOperationsAllowed
                    ? "The stored credential cannot be read on this server. Replace the credential."
                    : health.Message),
            (_, _, AiCredentialState.NotConfigured, _) => (AiConnectionStatus.UnavailableCredentialMissing,
                "No credential is configured for this connection."),
            (_, _, _, false) => (AiConnectionStatus.UnavailableEgressBlocked, endpoint.Error),
            _ => (AiConnectionStatus.Available, null),
        };

        return new AiConnectionView
        {
            Id = dto.Id,
            ProviderId = dto.ProviderId,
            ProviderDisplayName = descriptor?.DisplayName,
            ProviderInstalled = installed,
            DisplayName = dto.DisplayName,
            Enabled = dto.Enabled,
            EndpointHost = dto.EndpointHost,
            EndpointBaseUrl = dto.EndpointBaseUrl,
            ModelId = dto.ModelId,
            AllowedModels = AiConnectionModelList.Text(dto),
            AllowedPictureModels = AiConnectionModelList.Picture(dto),
            AuthenticationMode = dto.AuthenticationMode,
            Settings = ParseSettings(dto.SettingsJson),
            CredentialState = credentialState,
            CredentialRotatedUtc = credential?.RotatedUtc,
            CredentialRotatedBy = credential?.RotatedBy,
            Status = status,
            StatusReason = reason,
            SiteScopeKey = dto.SiteScopeKey,
            OwnerUserKey = dto.OwnerUserKey,
            OAuthStatus = oauthStatus,
            PlanUsageAuthorized = planUsageAuthorized,
            Revision = dto.Revision,
            CreatedUtc = dto.CreatedUtc,
            CreatedBy = dto.CreatedBy,
            UpdatedUtc = dto.UpdatedUtc,
            UpdatedBy = dto.UpdatedBy,
        };
    }

    private ValidatedSettings Validate(
        AiConnectionWriteRequest request,
        AiProviderDescriptor descriptor,
        bool allowExistingOAuthMode = false)
    {
        string displayName = request.DisplayName?.Trim() ?? string.Empty;
        if (displayName.Length == 0)
            throw new AiConnectionValidationException("DisplayName is required.");
        if (displayName.Length > ContentStudioAiConstants.MaxDisplayNameLength || displayName.Any(char.IsControl))
            throw new AiConnectionValidationException("DisplayName is too long or contains control characters.");

        if (!Enum.TryParse(request.AuthenticationMode?.Trim(), ignoreCase: true, out AiAuthenticationMode mode)
            || !Enum.IsDefined(mode))
        {
            throw new AiConnectionValidationException("AuthenticationMode is missing or unknown.");
        }

        bool oauthModeAllowed = allowExistingOAuthMode
            && mode == AiAuthenticationMode.OAuthAuthorizationCodePkce
            && AiImplementedAuthenticationModes.IsSupportedByFoundation(mode);
        if (!oauthModeAllowed && !AiImplementedAuthenticationModes.IsImplementedForConnectionConfiguration(mode))
            throw new AiConnectionValidationException($"Authentication mode '{mode}' is not implemented in this release.");
        if (!descriptor.AuthenticationModes.Contains(mode))
            throw new AiConnectionValidationException($"The provider does not declare authentication mode '{mode}'.");

        AiEndpointValidationResult endpoint = _endpoints.ValidateEndpoint(request.EndpointBaseUrl);
        if (!endpoint.IsValid)
            throw new AiConnectionValidationException(endpoint.Error ?? "The endpoint is not allowed.");
        Uri uri = endpoint.Endpoint!;

        if (mode == AiAuthenticationMode.TrustedLocalEndpoint
            && !AiOutboundEndpointValidator.IsLoopbackHost(endpoint.Host!)
            && !_options.CurrentValue.AllowPrivateNetworkEndpoints)
        {
            throw new AiConnectionValidationException(
                "Trusted local endpoints must be loopback, or private networks must be enabled by the deployment.");
        }

        string modelId = request.ModelId?.Trim() ?? string.Empty;
        if (modelId.Length > ContentStudioAiConstants.MaxModelIdLength || modelId.Any(char.IsControl))
            throw new AiConnectionValidationException("ModelId is too long or contains control characters.");

        Dictionary<string, string> settings = ValidateSettings(request.Settings, descriptor);
        string baseUrl = uri.GetLeftPart(UriPartial.Path);
        return new ValidatedSettings(
            displayName,
            mode,
            uri,
            endpoint.Host!,
            baseUrl,
            modelId,
            JsonSerializer.Serialize(settings, SettingsJsonOptions));
    }

    private static Dictionary<string, string> ValidateSettings(
        Dictionary<string, string>? input,
        AiProviderDescriptor descriptor)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (input is null)
            return result;
        if (input.Count > ContentStudioAiConstants.MaxSettingsCount)
            throw new AiConnectionValidationException("Too many settings.");

        foreach ((string key, string value) in input)
        {
            if (IsOAuthManagedSettingKey(key))
                throw new AiConnectionValidationException(
                    $"Setting '{key}' is managed by the OAuth authorization flow and cannot be supplied here.");

            AiConfigurationFieldDescriptor? field = descriptor.ConfigurationFields
                .FirstOrDefault(f => string.Equals(f.FieldId, key, StringComparison.Ordinal));
            if (field is null)
                throw new AiConnectionValidationException($"Unknown setting '{key}' for this provider.");
            if (field.Kind == AiConfigurationFieldKind.Password)
                throw new AiConnectionValidationException(
                    $"Setting '{key}' is a secret and must be supplied through the credential, not as a setting.");
            if (value is null || value.Length > ContentStudioAiConstants.MaxSettingValueLength || value.Any(char.IsControl))
                throw new AiConnectionValidationException($"Setting '{key}' is too long or contains control characters.");
            result[key] = value;
        }

        return result;
    }

    private static void RejectClientSuppliedOAuthSettings(Dictionary<string, string>? settings)
    {
        if (settings is null)
            return;

        foreach (string key in settings.Keys)
        {
            if (IsOAuthManagedSettingKey(key))
            {
                throw new AiConnectionValidationException(
                    $"Setting '{key}' is managed by the OAuth authorization flow and cannot be changed.");
            }
        }
    }

    private static bool IsOAuthManagedSettingKey(string key) =>
        string.Equals(key, OAuth.AiOAuthAuthorizationService.OAuthSettingKeys.ClientId, StringComparison.Ordinal)
        || string.Equals(key, OAuth.AiOAuthAuthorizationService.OAuthSettingKeys.TokenEndpoint, StringComparison.Ordinal)
        || string.Equals(key, OAuth.AiOAuthAuthorizationService.OAuthSettingKeys.RevocationEndpoint, StringComparison.Ordinal);

    private static string MergePreservingOAuthSettings(string existingJson, string incomingJson)
    {
        var merged = new Dictionary<string, string>(ParseSettings(incomingJson), StringComparer.Ordinal);
        foreach ((string key, string value) in ParseSettings(existingJson))
        {
            if (IsOAuthManagedSettingKey(key))
                merged[key] = value;
        }

        return JsonSerializer.Serialize(merged, SettingsJsonOptions);
    }

    private static string ValidateSecret(string? secret)
    {
        string value = secret?.Trim() ?? string.Empty;
        if (value.Length == 0)
            throw new AiConnectionValidationException("A credential value is required.");
        if (value.Length > ContentStudioAiConstants.MaxSecretLength)
            throw new AiConnectionValidationException("The credential value is too long.");
        if (value.Any(c => char.IsControl(c) || char.IsWhiteSpace(c)))
            throw new AiConnectionValidationException("The credential value contains whitespace or control characters.");
        return value;
    }

    private AiProviderDescriptor RequireInstalledDescriptor(string providerId) =>
        _providers.GetAvailableProviders()
            .FirstOrDefault(d => string.Equals(d.ProviderId, providerId, StringComparison.OrdinalIgnoreCase))
        ?? throw new AiConnectionPolicyException(
            PolicyReason.ProviderMissing,
            $"The provider package '{providerId}' is not installed.");

    private async Task<AiConnectionDto> RequireConnectionAsync(Guid id, CancellationToken cancellationToken) =>
        await _store.GetConnectionAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new AiConnectionNotFoundException("Connection not found.");

    private static bool IsPersonalOAuthOwnedByAnother(AiConnectionView view, Guid actorKey) =>
        string.Equals(view.AuthenticationMode, nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce), StringComparison.Ordinal)
        && view.OwnerUserKey != Guid.Empty
        && view.OwnerUserKey != actorKey;

    private static void EnsurePersonalOAuthActor(AiConnectionDto connection, Guid actorKey)
    {
        if (ParseStoredMode(connection.AuthenticationMode) == AiAuthenticationMode.OAuthAuthorizationCodePkce
            && connection.OwnerUserKey != Guid.Empty
            && connection.OwnerUserKey != actorKey)
        {
            throw new AiOAuthAccessDeniedException("This connection belongs to another user.");
        }
    }

    private static void EnsurePersonalOAuthActorForOutbound(AiConnectionDto connection, Guid? actingUserKey)
    {
        if (ParseStoredMode(connection.AuthenticationMode) != AiAuthenticationMode.OAuthAuthorizationCodePkce
            || connection.OwnerUserKey == Guid.Empty)
        {
            return;
        }

        if (actingUserKey is not Guid actor || actor != connection.OwnerUserKey)
        {
            throw new AiConnectionPolicyException(
                PolicyReason.CapabilityMissing,
                "The OAuth connection is not available without the owning user.");
        }
    }

    private static string PersistedStatus(AiConnectionDto dto, bool installed, bool hasCredential)
    {
        if (!installed)
            return AiConnectionStatus.UnavailableMissingProvider;
        if (!dto.Enabled)
            return AiConnectionStatus.Disabled;
        if (RequiresStoredSecret(ParseStoredMode(dto.AuthenticationMode)) && !hasCredential)
            return AiConnectionStatus.UnavailableCredentialMissing;
        return AiConnectionStatus.Available;
    }

    private static AiAuthenticationMode ParseStoredMode(string value) =>
        Enum.TryParse(value, ignoreCase: true, out AiAuthenticationMode mode) ? mode : AiAuthenticationMode.None;

    private static IReadOnlyDictionary<string, string> ParseSettings(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, SettingsJsonOptions)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private CancellationTokenSource CreateTimeout(CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        source.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.CurrentValue.RequestTimeoutSeconds, 1, 300)));
        return source;
    }

    private static AiConnectionAuditDto Audit(string action, AiConnectionDto connection, Guid actorKey, DateTime utc, string? detail) =>
        new()
        {
            Id = Guid.NewGuid(),
            OccurredUtc = utc,
            ActorKey = actorKey,
            Action = action,
            ConnectionId = connection.Id,
            ProviderId = connection.ProviderId,
            SiteRootKey = connection.SiteScopeKey,
            Detail = detail is null ? null : Cap(detail, 1024),
        };

    private static string Cap(string value, int max) => value.Length <= max ? value : value[..max];

    private sealed record ValidatedSettings(
        string DisplayName,
        AiAuthenticationMode Mode,
        Uri EndpointUri,
        string EndpointHost,
        string EndpointBaseUrl,
        string ModelId,
        string SettingsJson);
}
