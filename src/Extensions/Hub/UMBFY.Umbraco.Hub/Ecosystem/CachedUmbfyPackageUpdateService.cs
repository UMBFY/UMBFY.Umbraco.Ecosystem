using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Caches Ecosystem update evaluations for a bounded TTL.
/// Network failure returns Unavailable (never Current).
/// </summary>
public sealed class CachedUmbfyPackageUpdateService : IUmbfyPackageUpdateService
{
    private readonly IUmbfyEcosystemClient _client;
    private readonly IOptions<UmbfyEcosystemOptions> _options;
    private readonly ILogger<CachedUmbfyPackageUpdateService> _logger;
    private readonly object _gate = new();

    private UmbfyInstallationUpdatesDto? _cache;
    private DateTimeOffset _cacheExpiresUtc = DateTimeOffset.MinValue;

    public CachedUmbfyPackageUpdateService(
        IUmbfyEcosystemClient client,
        IOptions<UmbfyEcosystemOptions> options,
        ILogger<CachedUmbfyPackageUpdateService> logger)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<UmbfyInstallationUpdatesDto> GetUpdatesAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default)
    {
        if (!forceRefresh)
        {
            lock (_gate)
            {
                if (_cache is not null && DateTimeOffset.UtcNow < _cacheExpiresUtc)
                {
                    return _cache;
                }
            }
        }

        UmbfyInstallationUpdatesDto fresh;
        try
        {
            fresh = await _client.GetInstallationUpdatesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Package update check failed.");
            fresh = UmbfyInstallationUpdatesDto.Unavailable(LastSuccessfulCheckUtc());
        }

        if (!fresh.UpdateStatusAvailable)
        {
            // Keep last successful payload for display context, but mark unavailable.
            lock (_gate)
            {
                DateTimeOffset? lastChecked = _cache?.LastCheckedUtc ?? _cache?.EvaluatedUtc;
                if (_cache is { UpdateStatusAvailable: true })
                {
                    fresh = new UmbfyInstallationUpdatesDto
                    {
                        InstallationId = _cache.InstallationId,
                        UmbracoVersion = _cache.UmbracoVersion,
                        HubVersion = _cache.HubVersion,
                        PreferredChannel = _cache.PreferredChannel,
                        Packages = _cache.Packages,
                        EvaluatedUtc = _cache.EvaluatedUtc,
                        UpdateStatusAvailable = false,
                        LastCheckedUtc = lastChecked,
                    };
                }
                else
                {
                    fresh = UmbfyInstallationUpdatesDto.Unavailable(lastChecked);
                }

                // Short negative cache so UI can refresh without hammering.
                _cache = fresh;
                _cacheExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(5);
                return fresh;
            }
        }

        int minutes = _options.Value.UpdateCacheMinutes;
        if (minutes <= 0)
        {
            minutes = 180;
        }

        minutes = Math.Clamp(minutes, 60, 360);

        lock (_gate)
        {
            _cache = new UmbfyInstallationUpdatesDto
            {
                InstallationId = fresh.InstallationId,
                UmbracoVersion = fresh.UmbracoVersion,
                HubVersion = fresh.HubVersion,
                PreferredChannel = fresh.PreferredChannel,
                Packages = fresh.Packages,
                EvaluatedUtc = fresh.EvaluatedUtc,
                UpdateStatusAvailable = true,
                LastCheckedUtc = DateTimeOffset.UtcNow,
            };
            _cacheExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(minutes);
            return _cache;
        }
    }

    private DateTimeOffset? LastSuccessfulCheckUtc()
    {
        lock (_gate)
        {
            return _cache is { UpdateStatusAvailable: true }
                ? _cache.LastCheckedUtc ?? _cache.EvaluatedUtc
                : _cache?.LastCheckedUtc;
        }
    }
}
