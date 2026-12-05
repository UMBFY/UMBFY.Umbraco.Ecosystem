using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Ai.Credentials;
using UMBFY.Umbraco.ContentStudio.Ai.Egress;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

public sealed class AiOAuthAuthorizationService : IAiOAuthAuthorizationService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly IAiConnectionStore _store;
    private readonly IAiConnectionService _connections;
    private readonly IContentStudioAiProviderRegistry _providers;
    private readonly IAiCredentialProtector _protector;
    private readonly IAiKeyRingHealthService _keyRing;
    private readonly AiOutboundEndpointValidator _endpoints;
    private readonly IAiOAuthTokenClient _tokenClient;
    private readonly IAiOidcTokenValidator _idTokenValidator;
    private readonly AiOAuthRegistrationResolver _registrations;
    private readonly IDataProtectionProvider _dataProtection;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly ILogger<AiOAuthAuthorizationService> _logger;

    public AiOAuthAuthorizationService(
        IAiConnectionStore store,
        IAiConnectionService connections,
        IContentStudioAiProviderRegistry providers,
        IAiCredentialProtector protector,
        IAiKeyRingHealthService keyRing,
        AiOutboundEndpointValidator endpoints,
        IAiOAuthTokenClient tokenClient,
        IAiOidcTokenValidator idTokenValidator,
        AiOAuthRegistrationResolver registrations,
        IDataProtectionProvider dataProtection,
        IOptionsMonitor<ContentStudioAiOptions> options,
        ILogger<AiOAuthAuthorizationService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _protector = protector ?? throw new ArgumentNullException(nameof(protector));
        _keyRing = keyRing ?? throw new ArgumentNullException(nameof(keyRing));
        _endpoints = endpoints ?? throw new ArgumentNullException(nameof(endpoints));
        _tokenClient = tokenClient ?? throw new ArgumentNullException(nameof(tokenClient));
        _idTokenValidator = idTokenValidator ?? throw new ArgumentNullException(nameof(idTokenValidator));
        _registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
        _dataProtection = dataProtection ?? throw new ArgumentNullException(nameof(dataProtection));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AiOAuthBeginResult> BeginAsync(AiOAuthBeginRequest request, Guid actorKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureFoundationEnabled();
        if (actorKey == Guid.Empty)
            throw new AiOAuthAuthorizationException("An authenticated actor is required.");

        AiOAuthRegistrationResolver.ResolvedOAuthProvider resolved = await _registrations
            .ResolveForBeginAsync(request, cancellationToken)
            .ConfigureAwait(false);
        AiProviderDescriptor descriptor = RequireOAuthCapableProvider(request.ProviderId);

        string verifier = AiOAuthPkce.GenerateVerifier();
        string challenge = AiOAuthPkce.ChallengeS256(verifier);
        string state = AiOAuthPkce.GenerateState();
        string nonce = AiOAuthPkce.GenerateNonce();
        DateTime now = DateTime.UtcNow;
        Guid transactionId = Guid.NewGuid();
        string protectedVerifier = ProtectVerifier(transactionId, verifier);

        if (request.ConnectionId is Guid existingId)
            await EnsureActorOwnsConnectionAsync(existingId, actorKey, cancellationToken).ConfigureAwait(false);

        var transaction = new AiOAuthTransactionDto
        {
            Id = transactionId,
            State = state,
            Nonce = nonce,
            RedirectUri = request.RedirectUri,
            CodeVerifierProtected = protectedVerifier,
            ProviderId = descriptor.ProviderId,
            ConnectionId = request.ConnectionId,
            OwnerUserKey = actorKey,
            SiteScopeKey = request.SiteScopeKey,
            ClientId = resolved.ClientId,
            AuthorizationEndpoint = resolved.AuthorizationEndpoint,
            TokenEndpoint = resolved.TokenEndpoint,
            ScopesJson = JsonSerializer.Serialize(resolved.Scopes, JsonOptions),
            CreatedUtc = now,
            ExpiresUtc = now.Add(GetTransactionLifetime()),
            CorrelationId = transactionId.ToString("N", CultureInfo.InvariantCulture),
            ExpectedIss = resolved.ExpectedIssuer,
            ExpectedAud = resolved.ClientId,
            DisplayName = request.DisplayName?.Trim() ?? string.Empty,
            EndpointBaseUrl = resolved.EndpointBaseUrl,
            ModelId = request.ModelId?.Trim() ?? string.Empty,
            RequireIdToken = resolved.RequireIdToken,
            OidcMetadataAddress = resolved.MetadataAddress,
        };

        await _store.InsertOAuthTransactionAsync(transaction, cancellationToken).ConfigureAwait(false);

        var builder = new StringBuilder();
        builder.Append(transaction.AuthorizationEndpoint);
        builder.Append(transaction.AuthorizationEndpoint.Contains('?', StringComparison.Ordinal) ? '&' : '?');
        builder.Append("response_type=code&client_id=").Append(Uri.EscapeDataString(transaction.ClientId));
        builder.Append("&redirect_uri=").Append(Uri.EscapeDataString(transaction.RedirectUri));
        builder.Append("&scope=").Append(Uri.EscapeDataString(string.Join(' ', resolved.Scopes)));
        builder.Append("&state=").Append(Uri.EscapeDataString(state));
        builder.Append("&code_challenge=").Append(Uri.EscapeDataString(challenge));
        builder.Append("&code_challenge_method=S256");
        builder.Append("&nonce=").Append(Uri.EscapeDataString(nonce));

        return new AiOAuthBeginResult(new Uri(builder.ToString(), UriKind.Absolute), state, transactionId);
    }

    public async Task<AiConnectionView> CompleteCallbackAsync(
        AiOAuthCompleteRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureFoundationEnabled();
        if (actorKey == Guid.Empty)
            throw new AiOAuthAuthorizationException("An authenticated actor is required.");
        if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.State))
            throw new AiOAuthAuthorizationException("The authorization response is incomplete.");

        DateTime now = DateTime.UtcNow;
        AiOAuthTransactionDto? transaction = await _store
            .TryConsumeOAuthTransactionAsync(request.State.Trim(), actorKey, null, now, cancellationToken)
            .ConfigureAwait(false);
        if (transaction is null)
            throw new AiOAuthAuthorizationException("The authorization transaction is invalid, expired or already used.");

        if (transaction.OwnerUserKey != actorKey)
            throw new AiOAuthAccessDeniedException("This authorization belongs to another user.");

        string verifier = UnprotectVerifier(transaction.Id, transaction.CodeVerifierProtected);
        AiOAuthTokenResponse tokenResponse;
        try
        {
            tokenResponse = await _tokenClient.ExchangeCodeAsync(
                    new AiOAuthTokenExchangeRequest(
                        transaction.TokenEndpoint,
                        transaction.ClientId,
                        transaction.RedirectUri,
                        request.Code.Trim(),
                        verifier),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Content Studio OAuth code exchange failed for provider {ProviderId}.", transaction.ProviderId);
            throw new AiOAuthAuthorizationException("The provider could not complete authorization.");
        }

        if (transaction.RequireIdToken && string.IsNullOrWhiteSpace(tokenResponse.IdToken))
            throw new AiOAuthAuthorizationException("The identity token is missing.");

        if (!string.IsNullOrWhiteSpace(tokenResponse.IdToken))
        {
            await _idTokenValidator.ValidateIdTokenAsync(
                    tokenResponse.IdToken,
                    transaction.OidcMetadataAddress,
                    transaction.ExpectedIss,
                    transaction.ExpectedAud,
                    transaction.Nonce,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (tokenResponse.Status == AiOAuthConnectionStatus.AuthorizationDeclined)
            throw new AiOAuthAuthorizationException("The provider declined authorization.");

        AiProviderDescriptor descriptor = RequireOAuthCapableProvider(transaction.ProviderId);
        bool planAuthorized = InferPlanUsageAuthorized(_registrations.FindRegistration(transaction.ProviderId), tokenResponse);
        var material = new AiOAuthCredentialMaterial(
            tokenResponse.AccessToken,
            tokenResponse.RefreshToken,
            tokenResponse.AccessTokenExpiresAt,
            tokenResponse.ProviderAccountId,
            tokenResponse.GrantedScopes,
            tokenResponse.Status,
            planAuthorized,
            TokenRevision: 1);

        if (transaction.ConnectionId is Guid connectionId)
        {
            AiConnectionDto existing = await RequireConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false);
            await EnsureActorOwnsConnectionAsync(existing, actorKey, cancellationToken).ConfigureAwait(false);
            return await ReplaceOAuthCredentialAsync(existing, material, actorKey, now, cancellationToken).ConfigureAwait(false);
        }

        return await CreateOAuthConnectionAsync(transaction, descriptor, material, actorKey, now, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AiConnectionView> RefreshAsync(
        AiOAuthRefreshRequest request,
        Guid actorKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        EnsureFoundationEnabled();
        AiConnectionDto connection = await RequireConnectionAsync(request.ConnectionId, cancellationToken).ConfigureAwait(false);
        await EnsureActorOwnsConnectionAsync(connection, actorKey, cancellationToken).ConfigureAwait(false);
        EnsureOAuthMode(connection);

        AiOAuthCredentialMaterial current = await UnprotectOAuthAsync(connection, cancellationToken).ConfigureAwait(false);
        if (current.TokenRevision != request.ExpectedTokenRevision)
            throw new AiConnectionConcurrencyException("The OAuth credential was refreshed by another process.");

        if (string.IsNullOrEmpty(current.RefreshToken))
            throw new AiOAuthAuthorizationException("No refresh token is available.");

        RequireOAuthCapableProvider(connection.ProviderId);
        AiCredentialDto credentialRow = await _store.GetCredentialForConnectionAsync(connection.Id, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.CredentialMissing, "No credential is configured.");

        DateTime now = DateTime.UtcNow;
        Guid leaseOwner = Guid.NewGuid();
        DateTime leaseUntil = now.Add(GetRefreshLeaseDuration());
        bool leased = await _store.TryClaimOAuthRefreshLeaseAsync(
                connection.Id,
                credentialRow.Revision,
                current.TokenRevision,
                leaseOwner,
                now,
                leaseUntil,
                cancellationToken)
            .ConfigureAwait(false);
        if (!leased)
            throw new AiConnectionConcurrencyException("The OAuth credential is being refreshed by another process.");

        // Re-read connection + credential under the lease fence before contacting the provider.
        connection = await RequireConnectionAsync(request.ConnectionId, cancellationToken).ConfigureAwait(false);
        credentialRow = await _store.GetCredentialForConnectionAsync(connection.Id, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.CredentialMissing, "No credential is configured.");
        AiOAuthCredentialMaterial leasedMaterial = await UnprotectMaterialFromRowAsync(credentialRow, cancellationToken)
            .ConfigureAwait(false);
        if (leasedMaterial.TokenRevision != current.TokenRevision
            || string.IsNullOrEmpty(leasedMaterial.RefreshToken))
        {
            await _store.ClearOAuthRefreshLeaseAsync(connection.Id, cancellationToken).ConfigureAwait(false);
            throw new AiConnectionConcurrencyException("The OAuth credential was refreshed by another process.");
        }

        Dictionary<string, string> settings = ParseSettings(connection.SettingsJson);
        if (!settings.TryGetValue(OAuthSettingKeys.ClientId, out string? clientIdValue) || string.IsNullOrEmpty(clientIdValue))
            throw new AiOAuthAuthorizationException("OAuth client configuration is missing.");

        AiOAuthTokenResponse refreshed;
        try
        {
            string tokenEndpoint = settings.TryGetValue(OAuthSettingKeys.TokenEndpoint, out string? tokenEp) && !string.IsNullOrWhiteSpace(tokenEp)
                ? tokenEp
                : throw new AiOAuthAuthorizationException("OAuth token endpoint is not configured.");
            AiEndpointValidationResult tokenEndpointValidation = _endpoints.ValidateEndpoint(tokenEndpoint);
            if (!tokenEndpointValidation.IsValid)
                throw new AiOAuthAuthorizationException(tokenEndpointValidation.Error ?? "Token endpoint is blocked.");

            refreshed = await _tokenClient.RefreshAsync(
                    new AiOAuthTokenRefreshRequest(tokenEndpoint, clientIdValue, leasedMaterial.RefreshToken),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            await _store.ClearOAuthRefreshLeaseAsync(connection.Id, cancellationToken).ConfigureAwait(false);
            _logger.LogWarning(ex, "Content Studio OAuth refresh failed for connection {ConnectionId}.", connection.Id);
            throw new AiOAuthAuthorizationException("The provider could not refresh the token.");
        }

        if (refreshed.Status == AiOAuthConnectionStatus.UsageLimitReached)
        {
            await _store.ClearOAuthRefreshLeaseAsync(connection.Id, cancellationToken).ConfigureAwait(false);
            throw new AiOAuthAuthorizationException("The provider usage limit was reached.");
        }

        bool planAuthorized = InferPlanUsageAuthorized(_registrations.FindRegistration(connection.ProviderId), refreshed);
        var rotated = new AiOAuthCredentialMaterial(
            refreshed.AccessToken,
            refreshed.RefreshToken ?? leasedMaterial.RefreshToken,
            refreshed.AccessTokenExpiresAt ?? leasedMaterial.AccessTokenExpiresAt,
            refreshed.ProviderAccountId,
            refreshed.GrantedScopes.Count > 0 ? refreshed.GrantedScopes : leasedMaterial.GrantedScopes,
            refreshed.Status,
            planAuthorized,
            leasedMaterial.TokenRevision + 1);

        try
        {
            return await ReplaceOAuthCredentialAsync(connection, rotated, actorKey, now, cancellationToken, credentialRow.Revision)
                .ConfigureAwait(false);
        }
        finally
        {
            await _store.ClearOAuthRefreshLeaseAsync(connection.Id, cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<AiConnectionView> DisconnectAsync(Guid connectionId, Guid actorKey, CancellationToken cancellationToken = default)
    {
        EnsureFoundationEnabled();
        AiConnectionDto connection = await RequireConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false);
        await EnsureActorOwnsConnectionAsync(connection, actorKey, cancellationToken).ConfigureAwait(false);
        EnsureOAuthMode(connection);

        AiOAuthCredentialMaterial material = await UnprotectOAuthAsync(connection, cancellationToken).ConfigureAwait(false);
        Dictionary<string, string> settings = ParseSettings(connection.SettingsJson);
        settings.TryGetValue(OAuthSettingKeys.ClientId, out string? clientId);
        settings.TryGetValue(OAuthSettingKeys.RevocationEndpoint, out string? revocationEndpoint);
        string? refresh = material.RefreshToken ?? material.AccessToken;

        if (!string.IsNullOrEmpty(clientId) && !string.IsNullOrEmpty(refresh))
        {
            try
            {
                await _tokenClient.RevokeAsync(
                        new AiOAuthTokenRevokeRequest(
                            string.IsNullOrWhiteSpace(revocationEndpoint) ? null : revocationEndpoint,
                            clientId,
                            refresh),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogDebug(ex, "Content Studio OAuth revoke was best-effort for connection {ConnectionId}.", connectionId);
            }
        }

        int revision = connection.Revision;
        DateTime now = DateTime.UtcNow;
        bool deleted = await _store.DeleteCredentialAsync(
                connection,
                revision,
                Audit(AiConnectionAuditAction.OAuthDisconnect, connection, actorKey, now, "oauth disconnect"),
                AiConsentInvalidationReason.CredentialRemoved,
                cancellationToken)
            .ConfigureAwait(false);
        if (!deleted)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await _connections.GetAsync(connectionId, actorKey, cancellationToken).ConfigureAwait(false))!;
    }

    private async Task<AiConnectionView> CreateOAuthConnectionAsync(
        AiOAuthTransactionDto transaction,
        AiProviderDescriptor descriptor,
        AiOAuthCredentialMaterial material,
        Guid actorKey,
        DateTime now,
        CancellationToken cancellationToken)
    {
        string displayName = string.IsNullOrWhiteSpace(transaction.DisplayName)
            ? $"{descriptor.DisplayName} OAuth"
            : transaction.DisplayName.Trim();
        string endpoint = transaction.EndpointBaseUrl.Trim();
        AiOAuthProviderRegistration registration = _registrations.FindRegistration(transaction.ProviderId);

        var settings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [OAuthSettingKeys.ClientId] = transaction.ClientId,
            [OAuthSettingKeys.TokenEndpoint] = transaction.TokenEndpoint,
        };
        if (!string.IsNullOrWhiteSpace(registration.RevocationEndpoint))
            settings[OAuthSettingKeys.RevocationEndpoint] = registration.RevocationEndpoint.Trim();

        AiEndpointValidationResult endpointValidation = _endpoints.ValidateEndpoint(endpoint);
        if (!endpointValidation.IsValid)
            throw new AiOAuthAuthorizationException(endpointValidation.Error ?? "Endpoint is blocked.");

        Uri uri = endpointValidation.Endpoint!;
        var connection = new AiConnectionDto
        {
            Id = Guid.NewGuid(),
            SiteScopeKey = transaction.SiteScopeKey,
            OwnerUserKey = actorKey,
            ProviderId = descriptor.ProviderId,
            DisplayName = displayName,
            Enabled = true,
            EndpointHost = endpointValidation.Host!,
            EndpointBaseUrl = uri.GetLeftPart(UriPartial.Path),
            ModelId = transaction.ModelId ?? string.Empty,
            AuthenticationMode = nameof(AiAuthenticationMode.OAuthAuthorizationCodePkce),
            SettingsJson = JsonSerializer.Serialize(settings, JsonOptions),
            ProviderIdentityFingerprint = AiConnectionService.IdentityFingerprint(
                descriptor.ProviderId,
                uri,
                AiAuthenticationMode.OAuthAuthorizationCodePkce),
            Revision = 1,
            CreatedUtc = now,
            CreatedBy = actorKey,
            UpdatedUtc = now,
            UpdatedBy = actorKey,
        };

        var credentialId = Guid.NewGuid();
        AiCredentialDto credential = await ProtectOAuthMaterialAsync(connection.Id, credentialId, material, actorKey, now, cancellationToken)
            .ConfigureAwait(false);
        connection.CredentialId = credential.Id;
        connection.Status = PersistedOAuthStatus(material);

        await _store.InsertConnectionAsync(
                connection,
                credential,
                Audit(AiConnectionAuditAction.OAuthComplete, connection, actorKey, now, $"status={material.Status}"),
                cancellationToken)
            .ConfigureAwait(false);

        return (await _connections.GetAsync(connection.Id, actorKey, cancellationToken).ConfigureAwait(false))!;
    }

    private async Task<AiConnectionView> ReplaceOAuthCredentialAsync(
        AiConnectionDto connection,
        AiOAuthCredentialMaterial material,
        Guid actorKey,
        DateTime now,
        CancellationToken cancellationToken,
        int? expectedCredentialRevision = null)
    {
        AiCredentialDto? existingCredential = await _store.GetCredentialForConnectionAsync(connection.Id, cancellationToken)
            .ConfigureAwait(false);
        int credentialRevision = expectedCredentialRevision ?? existingCredential?.Revision ?? 1;

        Guid credentialId = existingCredential?.Id ?? Guid.NewGuid();
        AiCredentialDto credential = await ProtectOAuthMaterialAsync(
                connection.Id,
                credentialId,
                material,
                actorKey,
                now,
                cancellationToken)
            .ConfigureAwait(false);
        credential.Revision = credentialRevision + 1;
        credential.OAuthTokenRevision = material.TokenRevision;
        credential.RefreshLeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc;
        credential.RefreshLeaseOwner = Guid.Empty;

        connection.Status = PersistedOAuthStatus(material);
        connection.UpdatedUtc = now;
        connection.UpdatedBy = actorKey;
        int expectedConnectionRevision = connection.Revision;

        bool replaced = await _store.ReplaceCredentialAsync(
                connection,
                expectedConnectionRevision,
                credential,
                Audit(AiConnectionAuditAction.OAuthRefresh, connection, actorKey, now, $"status={material.Status};rev={material.TokenRevision}"),
                AiConsentInvalidationReason.CredentialReplaced,
                cancellationToken)
            .ConfigureAwait(false);
        if (!replaced)
            throw new AiConnectionConcurrencyException("The connection was changed by another user.");

        return (await _connections.GetAsync(connection.Id, actorKey, cancellationToken).ConfigureAwait(false))!;
    }

    private async Task<AiCredentialDto> ProtectOAuthMaterialAsync(
        Guid connectionId,
        Guid credentialId,
        AiOAuthCredentialMaterial material,
        Guid actorKey,
        DateTime now,
        CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException ex)
        {
            throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.KeyRingUnavailable, ex.Message);
        }

        ProtectedAiCredential protectedCredential = _protector.Protect(credentialId, material);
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
            OAuthTokenRevision = material.TokenRevision,
            RefreshLeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            RefreshLeaseOwner = Guid.Empty,
        };
    }

    private async Task<AiOAuthCredentialMaterial> UnprotectOAuthAsync(AiConnectionDto connection, CancellationToken cancellationToken)
    {
        return await UnprotectMaterialAsync(connection, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AiOAuthCredentialMaterial> UnprotectMaterialAsync(AiConnectionDto connection, CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException ex)
        {
            throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.KeyRingUnavailable, ex.Message);
        }

        AiCredentialDto credential = await _store.GetCredentialForConnectionAsync(connection.Id, cancellationToken)
                .ConfigureAwait(false)
            ?? throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.CredentialMissing, "No credential is configured.");

        return UnprotectMaterialFromRow(credential);
    }

    private async Task<AiOAuthCredentialMaterial> UnprotectMaterialFromRowAsync(
        AiCredentialDto credential,
        CancellationToken cancellationToken)
    {
        try
        {
            await _keyRing.EnsureCredentialOperationsAllowedAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AiKeyRingUnavailableException ex)
        {
            throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.KeyRingUnavailable, ex.Message);
        }

        return UnprotectMaterialFromRow(credential);
    }

    private AiOAuthCredentialMaterial UnprotectMaterialFromRow(AiCredentialDto credential)
    {
        AiCredentialMaterial material = _protector.Unprotect(credential.Id, credential.ProtectedPayload);
        return material as AiOAuthCredentialMaterial
            ?? throw new AiOAuthAuthorizationException("The connection does not hold OAuth credential material.");
    }

    private async Task EnsureActorOwnsConnectionAsync(Guid connectionId, Guid actorKey, CancellationToken cancellationToken)
    {
        AiConnectionDto connection = await RequireConnectionAsync(connectionId, cancellationToken).ConfigureAwait(false);
        await EnsureActorOwnsConnectionAsync(connection, actorKey, cancellationToken).ConfigureAwait(false);
    }

    private Task EnsureActorOwnsConnectionAsync(AiConnectionDto connection, Guid actorKey, CancellationToken cancellationToken)
    {
        if (ParseMode(connection.AuthenticationMode) == AiAuthenticationMode.OAuthAuthorizationCodePkce
            && connection.OwnerUserKey != actorKey)
        {
            throw new AiOAuthAccessDeniedException("This connection belongs to another user.");
        }

        return Task.CompletedTask;
    }

    private void EnsureOAuthMode(AiConnectionDto connection)
    {
        if (ParseMode(connection.AuthenticationMode) != AiAuthenticationMode.OAuthAuthorizationCodePkce)
            throw new AiOAuthAuthorizationException("The connection is not an OAuth connection.");
    }

    private AiProviderDescriptor RequireOAuthCapableProvider(string providerId)
    {
        AiProviderDescriptor? descriptor = _providers.GetAvailableProviders()
            .FirstOrDefault(d => string.Equals(d.ProviderId, providerId, StringComparison.OrdinalIgnoreCase));
        if (descriptor is null || _providers.FindProvider(providerId) is null)
            throw new AiConnectionPolicyException(AiConnectionService.PolicyReason.ProviderMissing, "The provider is not installed.");

        if (!descriptor.Capabilities.OAuthAuthorizationCodePkce
            && !descriptor.AuthenticationModes.Contains(AiAuthenticationMode.OAuthAuthorizationCodePkce))
        {
            throw new AiOAuthAuthorizationException("The provider does not support OAuth authorization.");
        }

        return descriptor;
    }

    private static bool InferPlanUsageAuthorized(AiOAuthProviderRegistration registration, AiOAuthTokenResponse tokenResponse) =>
        registration.SupportsPlanUsageAuthorization && tokenResponse.PlanUsageAuthorized;

    private TimeSpan GetRefreshLeaseDuration()
    {
        TimeSpan duration = _options.CurrentValue.OAuthRefreshLeaseDuration;
        return duration <= TimeSpan.Zero ? TimeSpan.FromMinutes(2) : duration;
    }

    private void EnsureFoundationEnabled()
    {
        if (!_options.CurrentValue.OAuthFoundationEnabled)
            throw new AiOAuthAuthorizationException("OAuth foundation is not enabled on this installation.");
    }

    private TimeSpan GetTransactionLifetime()
    {
        TimeSpan lifetime = _options.CurrentValue.OAuthTransactionLifetime;
        return lifetime <= TimeSpan.Zero ? TimeSpan.FromMinutes(10) : lifetime;
    }

    private string ProtectVerifier(Guid transactionId, string verifier) =>
        _dataProtection
            .CreateProtector(ContentStudioAiConstants.OAuthCodeVerifierPurpose, transactionId.ToString("N", CultureInfo.InvariantCulture))
            .Protect(verifier);

    private string UnprotectVerifier(Guid transactionId, string protectedVerifier) =>
        _dataProtection
            .CreateProtector(ContentStudioAiConstants.OAuthCodeVerifierPurpose, transactionId.ToString("N", CultureInfo.InvariantCulture))
            .Unprotect(protectedVerifier);

    private async Task<AiConnectionDto> RequireConnectionAsync(Guid id, CancellationToken cancellationToken) =>
        await _store.GetConnectionAsync(id, cancellationToken).ConfigureAwait(false)
        ?? throw new AiConnectionNotFoundException("Connection not found.");

    private static Dictionary<string, string> ParseSettings(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonOptions)
                ?? new Dictionary<string, string>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
    }

    private static string PersistedOAuthStatus(AiOAuthCredentialMaterial material) =>
        material.Status == AiOAuthConnectionStatus.Connected
            ? AiConnectionStatus.Available
            : AiConnectionStatus.UnavailableCredentialMissing;

    private static AiAuthenticationMode ParseMode(string value) =>
        Enum.TryParse(value, ignoreCase: true, out AiAuthenticationMode mode) ? mode : AiAuthenticationMode.None;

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
            Detail = detail,
        };

    internal static class OAuthSettingKeys
    {
        public const string ClientId = "oauth.clientId";
        public const string TokenEndpoint = "oauth.tokenEndpoint";
        public const string RevocationEndpoint = "oauth.revocationEndpoint";
    }

}