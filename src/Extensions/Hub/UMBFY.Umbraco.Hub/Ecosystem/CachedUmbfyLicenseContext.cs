using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Cached license context backed by <see cref="IUmbfyEcosystemClient.GetInstallationLicensesAsync"/>.
/// </summary>
/// <remarks>
/// Offline policy: a valid cached usable license within
/// <see cref="UmbfyEcosystemOptions.LicenseOfflineWindowHours"/> remains usable when Ecosystem
/// is unreachable. Past that window the result is Unavailable (or Expired when ValidUntil passed).
/// Never performs a synchronous remote call — safe for Umbraco boot.
/// </remarks>
public sealed class CachedUmbfyLicenseContext : IUmbfyLicenseContext, IUmbfyLicenseRefresher
{
    private readonly IUmbfyEcosystemClient _client;
    private readonly IOptions<UmbfyEcosystemOptions> _options;
    private readonly ILogger<CachedUmbfyLicenseContext> _logger;
    private readonly object _gate = new();

    private Dictionary<string, UmbfyLicenseInfo>? _byPackage;
    private DateTimeOffset _cacheExpiresUtc = DateTimeOffset.MinValue;
    private DateTimeOffset? _lastSuccessfulValidationUtc;
    private bool _lastFetchSucceeded;

    public CachedUmbfyLicenseContext(
        IUmbfyEcosystemClient client,
        IOptions<UmbfyEcosystemOptions> options,
        ILogger<CachedUmbfyLicenseContext> logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<UmbfyLicenseInfo> GetAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(packageId))
        {
            return UmbfyLicenseInfo.Unknown(packageId ?? string.Empty, "Package id is required.");
        }

        string key = packageId.Trim();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        if (TryGetFresh(key, now, out UmbfyLicenseInfo? cached) && cached is not null)
        {
            return cached;
        }

        if (FailedRecently(now))
        {
            return ResolveOfflineOrMissing(key, now);
        }

        await FetchAsync(cancellationToken).ConfigureAwait(false);

        if (TryGetFresh(key, DateTimeOffset.UtcNow, out UmbfyLicenseInfo? afterRefresh) && afterRefresh is not null)
        {
            return afterRefresh;
        }

        return ResolveOfflineOrMissing(key, DateTimeOffset.UtcNow);
    }

    /// <summary>Reads the licences from the portal now (an administrator's "check now").</summary>
    public Task RefreshAsync(CancellationToken cancellationToken = default) => FetchAsync(cancellationToken);

    private async Task FetchAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<UmbfyInstallationLicenseDto> licenses;
        try
        {
            licenses = await _client.GetInstallationLicensesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Installation license refresh failed.");
            MarkFetchFailed();
            return;
        }

        DateTimeOffset validatedUtc = DateTimeOffset.UtcNow;
        var map = new Dictionary<string, UmbfyLicenseInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (UmbfyInstallationLicenseDto license in licenses)
        {
            if (string.IsNullOrWhiteSpace(license.PackageId))
            {
                continue;
            }

            UmbfyLicenseInfo info = UmbfyLicenseMapper.FromInstallationLicense(
                license,
                validatedUtc,
                validatedUtc);
            map[license.PackageId.Trim()] = info;
        }

        int minutes = _options.Value.LicenseCacheMinutes;
        if (minutes <= 0)
        {
            minutes = 15;
        }

        minutes = Math.Clamp(minutes, 5, 360);

        lock (_gate)
        {
            _byPackage = map;
            _lastSuccessfulValidationUtc = validatedUtc;
            _lastFetchSucceeded = true;
            _cacheExpiresUtc = validatedUtc.AddMinutes(minutes);
        }
    }

    private void MarkFetchFailed()
    {
        lock (_gate)
        {
            _lastFetchSucceeded = false;
            // Licences are checked while pages are served, so a portal that is down is only asked again after a while.
            _cacheExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5);
        }
    }

    private bool FailedRecently(DateTimeOffset now)
    {
        lock (_gate)
        {
            return !_lastFetchSucceeded && now < _cacheExpiresUtc;
        }
    }

    private bool TryGetFresh(string packageId, DateTimeOffset now, out UmbfyLicenseInfo? info)
    {
        lock (_gate)
        {
            if (_byPackage is null || now >= _cacheExpiresUtc || !_lastFetchSucceeded)
            {
                info = null;
                return false;
            }

            if (_byPackage.TryGetValue(packageId, out UmbfyLicenseInfo? found))
            {
                info = found;
                return true;
            }

            // Successful fetch with no row for this package → Unlicensed (fresh).
            info = new UmbfyLicenseInfo
            {
                PackageId = packageId,
                State = UmbfyLicenseState.Unlicensed,
                IsUsable = false,
                Reason = "No license is assigned for this package.",
                LastValidatedUtc = _lastSuccessfulValidationUtc,
            };
            return true;
        }
    }

    private UmbfyLicenseInfo ResolveOfflineOrMissing(string packageId, DateTimeOffset now)
    {
        lock (_gate)
        {
            int offlineHours = _options.Value.LicenseOfflineWindowHours;
            if (offlineHours <= 0)
            {
                offlineHours = 72;
            }

            offlineHours = Math.Clamp(offlineHours, 1, 168);
            TimeSpan offlineWindow = TimeSpan.FromHours(offlineHours);

            if (_byPackage is not null
                && _lastSuccessfulValidationUtc is { } lastOk
                && now - lastOk <= offlineWindow
                && _byPackage.TryGetValue(packageId, out UmbfyLicenseInfo? cached))
            {
                if (cached.IsUsable)
                {
                    // Keep usable within offline window; annotate reason.
                    return new UmbfyLicenseInfo
                    {
                        PackageId = cached.PackageId,
                        State = cached.State,
                        IsUsable = true,
                        ValidUntil = cached.ValidUntil,
                        Reason = "Using cached license while Ecosystem is offline.",
                        LastValidatedUtc = cached.LastValidatedUtc ?? lastOk,
                        LicenseId = cached.LicenseId,
                        PlanName = cached.PlanName,
                        ManageSubscriptionUrl = cached.ManageSubscriptionUrl,
                        Capabilities = cached.Capabilities,
                        SiteAllowance = cached.SiteAllowance,
                        Limits = cached.Limits,
                    };
                }

                if (cached.ValidUntil is { } until && until < now)
                {
                    return new UmbfyLicenseInfo
                    {
                        PackageId = packageId,
                        State = UmbfyLicenseState.Expired,
                        IsUsable = false,
                        ValidUntil = until,
                        Reason = "Cached license has expired.",
                        LastValidatedUtc = cached.LastValidatedUtc ?? lastOk,
                        LicenseId = cached.LicenseId,
                        PlanName = cached.PlanName,
                        ManageSubscriptionUrl = cached.ManageSubscriptionUrl,
                        Capabilities = cached.Capabilities,
                        SiteAllowance = cached.SiteAllowance,
                        Limits = cached.Limits,
                    };
                }

                return cached;
            }

            if (_byPackage is not null
                && _lastSuccessfulValidationUtc is { } staleOk
                && _byPackage.TryGetValue(packageId, out UmbfyLicenseInfo? stale)
                && stale.ValidUntil is { } staleUntil
                && staleUntil < now)
            {
                return new UmbfyLicenseInfo
                {
                    PackageId = packageId,
                    State = UmbfyLicenseState.Expired,
                    IsUsable = false,
                    ValidUntil = staleUntil,
                    Reason = "License expired and offline cache window has elapsed.",
                    LastValidatedUtc = stale.LastValidatedUtc ?? staleOk,
                    PlanName = stale.PlanName,
                    ManageSubscriptionUrl = stale.ManageSubscriptionUrl,
                    Capabilities = stale.Capabilities,
                    SiteAllowance = stale.SiteAllowance,
                    Limits = stale.Limits,
                };
            }

            return UmbfyLicenseInfo.Unavailable(
                packageId,
                _lastSuccessfulValidationUtc,
                _lastSuccessfulValidationUtc is null
                    ? "License status is unavailable (Ecosystem unreachable; no cached license)."
                    : "License status is unavailable (offline cache window elapsed).");
        }
    }
}
