using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>Activation + status surface for Site Transfer commercial licensing.</summary>
public interface ISiteTransferLicenseService
{
    Task<SiteTransferLicenseStatus> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<LicenseActivationResult> ActivateAsync(
        string envelopeJson,
        string actor,
        CancellationToken cancellationToken = default);

    Task ClearAsync(string actor, CancellationToken cancellationToken = default);
}

public sealed class SiteTransferLicenseService : ISiteTransferLicenseService
{
    private readonly IUmbfyEntitlementService _entitlements;
    private readonly ISignedLicenseValidator _validator;
    private readonly ISiteTransferLicenseStore _store;
    private readonly IUmbfyLicenseContext _hub;
    private readonly ILogger<SiteTransferLicenseService> _logger;
    private readonly SiteTransferDevelopmentHost? _development;

    public SiteTransferLicenseService(
        IUmbfyEntitlementService entitlements,
        ISignedLicenseValidator validator,
        ISiteTransferLicenseStore store,
        IUmbfyLicenseContext hub,
        ILogger<SiteTransferLicenseService> logger,
        SiteTransferDevelopmentHost? development = null)
    {
        _entitlements = entitlements;
        _validator = validator;
        _store = store;
        _hub = hub;
        _logger = logger;
        _development = development;
    }

    public async Task<SiteTransferLicenseStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        LicenseActivationRecord? record = await _store.GetActivationRecordAsync(cancellationToken).ConfigureAwait(false);
        SignedLicensePayload? payload = null;
        string? signedError = null;
        if (record is not null)
        {
            SignedLicenseValidationResult validation = SiteTransferLicenceProduct.Validate(_validator, record.EnvelopeJson);
            signedError = validation.IsValid && validation.Payload is not null
                ? SiteTransferLicenceDomains.Read(record.EnvelopeJson, validation.Payload).Refuse(_development?.Host)
                : validation.Error;
            payload = signedError is null ? validation.Payload : null;
        }

        UmbfyLicenseInfo hub = await SafeHubAsync(cancellationToken).ConfigureAwait(false);
        bool development = _development?.IsCurrent == true;
        string edition = development
            ? SiteTransferDevelopmentHost.Edition
            : payload?.Edition ?? SiteTransferEntitlementPolicy.NormalizeEdition(hub.Edition, hub.PlanName);

        var granted = new List<string>();
        var restricted = new List<string>();
        foreach (string capability in SiteTransferFeatures.All.Select(f => f.Key))
        {
            EntitlementDecision decision = await _entitlements
                .EvaluateAsync(SiteTransferConstants.PackageId, capability, cancellationToken)
                .ConfigureAwait(false);
            if (decision.Allowed)
            {
                granted.Add(capability);
            }
            else
            {
                restricted.Add(capability);
            }
        }

        bool activated = payload is not null;
        return new SiteTransferLicenseStatus(
            Edition: edition,
            Activated: activated,
            LicenseId: payload?.LicenseId ?? hub.LicenseId,
            ExpiresUtc: payload?.ExpiresUtc ?? hub.ValidUntil,
            HubState: hub.State.ToString(),
            HubUsable: hub.IsUsable,
            LastValidatedUtc: hub.LastValidatedUtc ?? record?.ActivatedUtc,
            Connectivity: hub.State == UmbfyLicenseState.Unavailable ? "HubUnavailable" : "HubReachableOrCached",
            GrantedCapabilities: granted,
            RestrictedCapabilities: restricted,
            SignedLicenseError: signedError,
            PolicyVersion: SiteTransferEntitlementPolicy.Version,
            LicensedSiteAllowance: payload?.LicensedSiteAllowance,
            SiteCountingModel: "LogicalEnvironment — application nodes in a load-balanced site do not consume additional licenses.",
            Warnings: BuildWarnings(payload, hub, signedError, development));
    }

    public async Task<LicenseActivationResult> ActivateAsync(
        string envelopeJson,
        string actor,
        CancellationToken cancellationToken = default)
    {
        SignedLicenseValidationResult validation = SiteTransferLicenceProduct.Validate(_validator, envelopeJson);
        if (!validation.IsValid || validation.Payload is null)
        {
            _logger.LogWarning("ENV-14 license activation rejected: {Error}", validation.Error);
            return new LicenseActivationResult(false, validation.Error ?? "Invalid license.", null);
        }

        if (SiteTransferLicenceDomains.Read(envelopeJson, validation.Payload).Refuse(_development?.Host) is { } reason)
        {
            _logger.LogWarning("ENV-14 license activation rejected: {Error}", reason);
            return new LicenseActivationResult(false, reason, null);
        }

        await _store.SaveEnvelopeAsync(envelopeJson.Trim(), actor, cancellationToken).ConfigureAwait(false);
        _logger.LogInformation(
            "ENV-14 license activated licenseId={LicenseId} edition={Edition} by={Actor}",
            validation.Payload.LicenseId,
            validation.Payload.Edition,
            actor);
        return new LicenseActivationResult(true, "License activated.", validation.Payload.Edition);
    }

    public async Task ClearAsync(string actor, CancellationToken cancellationToken = default)
    {
        await _store.ClearAsync(cancellationToken).ConfigureAwait(false);
        _logger.LogInformation("ENV-14 license cleared by {Actor}", actor);
    }

    private async Task<UmbfyLicenseInfo> SafeHubAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await SiteTransferLicenceProduct.GetHubLicenceAsync(_hub, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return UmbfyLicenseInfo.Unavailable(
                SiteTransferConstants.PackageId,
                reason: "Hub license context unavailable.");
        }
    }

    private static IReadOnlyList<string> BuildWarnings(
        SignedLicensePayload? payload,
        UmbfyLicenseInfo hub,
        string? signedError,
        bool development)
    {
        var warnings = new List<string>();
        if (signedError is not null)
        {
            warnings.Add("The stored license is not used: " + signedError);
        }

        if (payload is null && !hub.IsUsable)
        {
            warnings.Add(development
                ? "Everything is free here. Deploying to a site that is not on localhost or *.test needs a paid licence."
                : "Running in Free edition. Paid operations require a valid signed license.");
        }

        if (hub.State == UmbfyLicenseState.Unavailable && payload is not null)
        {
            warnings.Add("Hub unreachable; using offline signed license validation.");
        }

        return warnings;
    }
}

public sealed record SiteTransferLicenseStatus(
    string Edition,
    bool Activated,
    string? LicenseId,
    DateTimeOffset? ExpiresUtc,
    string HubState,
    bool HubUsable,
    DateTimeOffset? LastValidatedUtc,
    string Connectivity,
    IReadOnlyList<string> GrantedCapabilities,
    IReadOnlyList<string> RestrictedCapabilities,
    string? SignedLicenseError,
    string PolicyVersion,
    int? LicensedSiteAllowance,
    string SiteCountingModel,
    IReadOnlyList<string> Warnings);

public sealed record LicenseActivationResult(bool Succeeded, string Message, string? Edition);
