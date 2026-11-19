using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

namespace UMBFY.Umbraco.EnvironmentManager.Configuration;

/// <summary>
/// Caches backoffice-saved settings for the options pipeline and publishes a change token so
/// <see cref="Microsoft.Extensions.Options.IOptionsMonitor{TOptions}" /> consumers pick up saves
/// without an application restart.
/// </summary>
public sealed class LocalSettingsOverlay
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<LocalSettingsOverlay> _logger;
    private readonly object _gate = new();

    private LocalSettings? _cached;
    private ConfigurationReloadToken _reloadToken = new();

    public LocalSettingsOverlay(IServiceProvider serviceProvider, ILogger<LocalSettingsOverlay> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    /// <summary>
    /// Stored settings, loaded on first use. An unavailable database (first boot, pre-migration)
    /// yields <see cref="LocalSettings.Empty" /> and is retried on the next read.
    /// </summary>
    public LocalSettings Current
    {
        get
        {
            LocalSettings? cached = _cached;
            if (cached is not null)
            {
                return cached;
            }

            LocalSettings loaded = Load();
            lock (_gate)
            {
                // Only cache a materialised row; keep retrying while the table is absent.
                if (loaded.HasAnyValue)
                {
                    _cached = loaded;
                }
            }

            return loaded;
        }
    }

    public IChangeToken GetReloadToken() => _reloadToken;

    /// <summary>Drops the cache and signals options consumers that values changed.</summary>
    public void Invalidate(LocalSettings? known = null)
    {
        ConfigurationReloadToken previous;
        lock (_gate)
        {
            _cached = known is { HasAnyValue: true } ? known : null;
            previous = _reloadToken;
            _reloadToken = new ConfigurationReloadToken();
        }

        previous.OnReload();
    }

    private LocalSettings Load()
    {
        try
        {
            ILocalSettingsStore? store = _serviceProvider.GetService<ILocalSettingsStore>();
            if (store is null)
            {
                return LocalSettings.Empty;
            }

            return store.GetAsync().GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Environment Manager local settings overlay could not be loaded; using configuration only.");
            return LocalSettings.Empty;
        }
    }
}
