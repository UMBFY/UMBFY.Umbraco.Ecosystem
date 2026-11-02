using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IInstallationActivationService
{
    /// <summary>
    /// Starts a short-lived activation handshake for an authenticated installation.
    /// Returns a portal URL containing the raw code (never persisted).
    /// </summary>
    Task<InstallationActivationStartResult> StartActivationAsync(
        Guid installationId,
        InstallationActivationStartRequest? request = null,
        CancellationToken cancellationToken = default);

    /// <summary>Portal preview of a pending activation by raw code.</summary>
    Task<InstallationActivationPendingDto?> GetPendingActivationAsync(
        string rawCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Binds the installation to the caller's organization and consumes the activation code.
    /// </summary>
    Task<InstallationActivationConfirmResult> ConfirmActivationAsync(
        Guid userId,
        Guid organizationId,
        string rawCode,
        InstallationActivationConfirmRequest? request = null,
        CancellationToken cancellationToken = default);

    /// <summary>Hub poll for claim / pending status.</summary>
    Task<InstallationActivationStatusDto> PollActivationStatusAsync(
        Guid installationId,
        CancellationToken cancellationToken = default);
}
