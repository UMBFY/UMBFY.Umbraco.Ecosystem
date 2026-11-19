using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Persistence for administrator-editable local settings (singleton row).</summary>
public interface ILocalSettingsStore
{
    /// <summary>
    /// Reads stored settings. Returns <see cref="LocalSettings.Empty" /> when nothing is stored,
    /// and never throws for a missing table (the package may not have migrated yet).
    /// </summary>
    Task<LocalSettings> GetAsync(CancellationToken cancellationToken = default);

    Task<LocalSettings> SaveAsync(LocalSettings settings, CancellationToken cancellationToken = default);
}
