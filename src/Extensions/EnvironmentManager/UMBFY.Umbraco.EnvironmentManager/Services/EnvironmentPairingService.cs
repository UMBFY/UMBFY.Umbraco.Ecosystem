using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Issues and redeems pairing codes so connecting two environments is a single copy/paste
/// instead of hand-transcribing a base URL, an identity, and an API key into two sites.
/// Safety is unchanged: the SSRF endpoint policy, registry validation, and deny-by-default
/// mutation model all still apply after a redeem.
/// </summary>
public sealed class EnvironmentPairingService : IEnvironmentPairingService
{
    private readonly EnvironmentRegistryService _environments;
    private readonly EnvironmentConnectionService _connections;
    private readonly ICredentialAdministrationService _credentialAdministration;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IPromotionRouteService _routes;
    private readonly RemoteEndpointValidator _endpointValidator;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly ILocalSettingsService _settings;
    private readonly IEnvironmentManagerModule _module;
    private readonly ILogger<EnvironmentPairingService> _logger;

    public EnvironmentPairingService(
        EnvironmentRegistryService environments,
        EnvironmentConnectionService connections,
        ICredentialAdministrationService credentialAdministration,
        IEnvironmentCredentialStore credentials,
        IPromotionRouteService routes,
        RemoteEndpointValidator endpointValidator,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        ILocalSettingsService settings,
        IEnvironmentManagerModule module,
        ILogger<EnvironmentPairingService> logger)
    {
        _environments = Ensure.NotNull(environments, nameof(environments));
        _connections = Ensure.NotNull(connections, nameof(connections));
        _credentialAdministration = Ensure.NotNull(credentialAdministration, nameof(credentialAdministration));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _routes = Ensure.NotNull(routes, nameof(routes));
        _endpointValidator = Ensure.NotNull(endpointValidator, nameof(endpointValidator));
        _options = Ensure.NotNull(options, nameof(options));
        _settings = Ensure.NotNull(settings, nameof(settings));
        _module = Ensure.NotNull(module, nameof(module));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public async Task<PairingIssueResult> IssueAsync(
        PairingIssueRequest request,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(request, nameof(request));
        actor = string.IsNullOrWhiteSpace(actor) ? "backoffice" : actor.Trim();

        EnvironmentManagerOptions options = _options.CurrentValue;
        Uri baseUrl = request.BaseUrl
            ?? throw new ArgumentException("A public base URL is required to issue a pairing code.", nameof(request));

        var warnings = new List<string>();
        if (!string.Equals(baseUrl.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("This code carries an API key over a plain-HTTP base URL. Use HTTPS for anything but local development.");
        }

        if (RemoteEndpointValidator.IsLoopbackHost(baseUrl.Host))
        {
            warnings.Add($"The base URL ({baseUrl}) is loopback-only, so another machine cannot reach it. Override it with the URL peers will call.");
        }

        if (string.Equals(options.LocalIdentity, "ENV-LOCAL", StringComparison.OrdinalIgnoreCase))
        {
            warnings.Add("This environment still uses the placeholder identity 'ENV-LOCAL'. Give it a real identity in Settings before pairing production.");
        }

        if (request.AllowDeployments && !options.AllowInboundDeployments)
        {
            LocalSettingsSaveResult saved = await _settings
                .SaveAsync(new LocalSettings { AllowInboundDeployments = true }, actor, cancellationToken)
                .ConfigureAwait(false);
            if (!saved.Succeeded)
            {
                throw new InvalidOperationException(saved.Error);
            }

            warnings.Add("This site now accepts deployments from sites that hold its deploy key. You can turn that off in Settings.");
        }

        InboundAccess access = request.AllowDeployments ? InboundAccess.Deploy : InboundAccess.Read;
        Guid credentialId = request.AllowDeployments
            ? EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId
            : EnvironmentManagerConstants.LocalInboundReadCredentialEnvironmentId;

        // Reuse the existing inbound key when one exists: rotating here would silently break
        // every environment already paired with this site.
        string apiKey;
        string reference;
        StoredCredentialMetadata? existing = await _credentials
            .GetMetadataAsync(credentialId, cancellationToken)
            .ConfigureAwait(false);

        string? reused = existing is { HasSecret: true }
            ? await _credentials
                .GetApiKeyAsync(
                    credentialId,
                    existing.CredentialReference,
                    cancellationToken)
                .ConfigureAwait(false)
            : null;

        if (!string.IsNullOrWhiteSpace(reused))
        {
            apiKey = reused;
            reference = existing!.CredentialReference;
            warnings.Add("The code reuses this site's existing inbound key, so environments already paired keep working. Rotate the key in Settings if it may have leaked.");
        }
        else
        {
            CredentialRotationResult generated = await _credentialAdministration
                .GenerateLocalRemoteApiKeyAsync(access, actor, cancellationToken)
                .ConfigureAwait(false);
            apiKey = generated.PlaintextSecret;
            reference = generated.CredentialReference;
        }

        EnvironmentType type = Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, ignoreCase: true, out EnvironmentType parsed)
            ? parsed
            : EnvironmentType.Custom;

        DateTimeOffset expires = DateTimeOffset.UtcNow + NormaliseLifetime(request.Lifetime);
        var payload = new PairingPayload
        {
            Version = PairingCode.CurrentVersion,
            BaseUrl = baseUrl.GetLeftPart(UriPartial.Authority),
            Identity = options.LocalIdentity.Trim(),
            Name = BuildSuggestedName(options.LocalIdentity, type),
            EnvironmentType = type.ToString(),
            ApiKey = apiKey,
            ProtocolVersion = ProtocolVersion.Current,
            PackageVersion = _module.Version,
            ExpiresUnixSeconds = expires.ToUnixTimeSeconds(),
        };

        string code = PairingCode.Encode(payload);
        _logger.LogInformation(
            "Environment Manager pairing code issued by {Actor} for identity {Identity} (fingerprint {Fingerprint}, expires {Expires:u}).",
            actor,
            payload.Identity,
            PairingCode.Fingerprint(code),
            expires);

        return new PairingIssueResult(
            code,
            payload.Identity,
            payload.EnvironmentType,
            new Uri(payload.BaseUrl, UriKind.Absolute),
            expires,
            reference,
            warnings);
    }

    public async Task<PairingRedeemResult> RedeemAsync(
        PairingRedeemRequest request,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(request, nameof(request));
        actor = string.IsNullOrWhiteSpace(actor) ? "backoffice" : actor.Trim();

        PairingCodeDecodeResult decoded = PairingCode.TryDecode(request.Code, DateTimeOffset.UtcNow);
        if (!decoded.IsValid || decoded.Payload is null)
        {
            return PairingRedeemResult.Fail(decoded.ErrorCode ?? "PairingCodeInvalid", decoded.Error ?? "The pairing code is not valid.");
        }

        PairingPayload payload = decoded.Payload;
        if (!Uri.TryCreate(payload.BaseUrl, UriKind.Absolute, out Uri? endpoint))
        {
            return PairingRedeemResult.Fail("PairingEndpointInvalid", $"The pairing code contains an unusable base URL ('{payload.BaseUrl}').");
        }

        EndpointValidationResult endpointValidation = _endpointValidator.Validate(endpoint);
        if (!endpointValidation.IsValid)
        {
            return PairingRedeemResult.Fail("PairingEndpointRejected", endpointValidation.Error ?? "The endpoint in the pairing code is not allowed.");
        }

        EnvironmentManagerOptions options = _options.CurrentValue;
        if (string.Equals(payload.Identity, options.LocalIdentity, StringComparison.OrdinalIgnoreCase))
        {
            return PairingRedeemResult.Fail(
                "PairingSelfReference",
                $"That code was issued by this same environment ('{payload.Identity}'). Generate it on the other site instead.");
        }

        if (!Enum.TryParse<EnvironmentType>(payload.EnvironmentType, ignoreCase: true, out EnvironmentType type))
        {
            type = EnvironmentType.Custom;
        }

        string name = string.IsNullOrWhiteSpace(request.NameOverride)
            ? payload.Name
            : request.NameOverride.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            name = payload.Identity;
        }

        IReadOnlyList<ManagedEnvironment> registered = await _environments
            .ListAsync(cancellationToken)
            .ConfigureAwait(false);

        ManagedEnvironment? existing = registered.FirstOrDefault(e =>
            string.Equals(e.Connection.ExpectedRemoteIdentity, payload.Identity, StringComparison.OrdinalIgnoreCase))
            ?? registered.FirstOrDefault(e =>
                e.Endpoint is not null
                && Uri.Compare(
                    e.Endpoint,
                    endpoint,
                    UriComponents.SchemeAndServer,
                    UriFormat.SafeUnescaped,
                    StringComparison.OrdinalIgnoreCase) == 0);

        ManagedEnvironment? environment;
        bool replaced = false;
        try
        {
            if (existing is not null)
            {
                replaced = true;
                var update = new EnvironmentRegistrationRequest(
                    name: string.IsNullOrWhiteSpace(request.NameOverride) ? existing.Name : name,
                    type: type,
                    endpoint: endpoint,
                    isEnabled: true,
                    id: existing.Id,
                    authenticationType: AuthenticationType.ApiKey,
                    expectedRemoteIdentity: payload.Identity,
                    apiKey: payload.ApiKey);

                environment = await _environments
                    .UpdateAsync(existing.Id, update, actor, cancellationToken)
                    .ConfigureAwait(false);
            }
            else
            {
                var create = new EnvironmentRegistrationRequest(
                    name: EnsureUniqueName(name, registered),
                    type: type,
                    endpoint: endpoint,
                    isEnabled: true,
                    id: null,
                    authenticationType: AuthenticationType.ApiKey,
                    expectedRemoteIdentity: payload.Identity,
                    apiKey: payload.ApiKey);

                environment = await _environments
                    .RegisterAsync(create, actor, cancellationToken)
                    .ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            return PairingRedeemResult.Fail("PairingRegistrationRejected", ex.Message);
        }

        if (environment is null)
        {
            return PairingRedeemResult.Fail("PairingRegistrationFailed", "The environment could not be registered from this pairing code.");
        }

        // Prove the pairing immediately — a code that registers but cannot connect is not "done".
        ConnectionProbeResult? probe = null;
        try
        {
            probe = await _connections
                .TestConnectionAsync(environment.Id, actor, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Pairing succeeded but the first connection probe for {EnvironmentId} failed.", environment.Id);
        }

        var routeIds = new List<Guid>();
        ManagedEnvironment? local = registered.FirstOrDefault(e => e.Type == EnvironmentType.Local);
        if (local is not null && (request.CreateRouteFromLocal || request.CreateRouteToLocal))
        {
            if (request.CreateRouteFromLocal)
            {
                routeIds.Add(await UpsertRouteAsync(local.Id, environment.Id, actor, cancellationToken).ConfigureAwait(false));
            }

            if (request.CreateRouteToLocal)
            {
                routeIds.Add(await UpsertRouteAsync(environment.Id, local.Id, actor, cancellationToken).ConfigureAwait(false));
            }
        }

        _logger.LogInformation(
            "Environment Manager pairing redeemed by {Actor}: {Identity} registered as {EnvironmentId} (replaced existing: {Replaced}).",
            actor,
            payload.Identity,
            environment.Id,
            replaced);

        ManagedEnvironment? refreshed = await _environments.GetAsync(environment.Id, cancellationToken).ConfigureAwait(false);
        return new PairingRedeemResult(true, refreshed ?? environment, probe, replaced, routeIds);
    }

    private async Task<Guid> UpsertRouteAsync(Guid source, Guid target, string actor, CancellationToken cancellationToken)
    {
        PromotionRoute route = await _routes
            .UpsertRouteAsync(source, target, isEnabled: true, actor, cancellationToken)
            .ConfigureAwait(false);
        return route.Id;
    }

    private static TimeSpan NormaliseLifetime(TimeSpan? requested)
    {
        if (requested is null or { TotalMinutes: <= 0 })
        {
            return PairingCode.DefaultLifetime;
        }

        // Keep the window short; a pairing code carries a live credential.
        return requested.Value > TimeSpan.FromHours(24) ? TimeSpan.FromHours(24) : requested.Value;
    }

    private static string BuildSuggestedName(string identity, EnvironmentType type)
    {
        string trimmed = identity.Trim();
        return trimmed.Contains(type.ToString(), StringComparison.OrdinalIgnoreCase)
            ? trimmed
            : $"{type} ({trimmed})";
    }

    private static string EnsureUniqueName(string name, IReadOnlyList<ManagedEnvironment> registered)
    {
        bool Taken(string candidate) =>
            registered.Any(e => string.Equals(e.Name, candidate, StringComparison.OrdinalIgnoreCase));

        if (!Taken(name))
        {
            return name;
        }

        for (int suffix = 2; suffix < 50; suffix++)
        {
            string candidate = $"{name} {suffix}";
            if (!Taken(candidate))
            {
                return candidate;
            }
        }

        return $"{name} {Guid.NewGuid().ToString("N")[..6]}";
    }
}
