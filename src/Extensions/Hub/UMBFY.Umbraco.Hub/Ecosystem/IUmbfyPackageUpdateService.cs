using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Shared Hub update check against the Ecosystem release catalog.
/// Packages must not call Ecosystem independently for update state.
/// </summary>
public interface IUmbfyPackageUpdateService
{
    Task<UmbfyInstallationUpdatesDto> GetUpdatesAsync(
        bool forceRefresh = false,
        CancellationToken cancellationToken = default);
}
