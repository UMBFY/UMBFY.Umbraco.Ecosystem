using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IInstallationService
{
    Task<InstallationRegistrationResult> RegisterAsync(
        InstallationRegistrationRequest request,
        CancellationToken cancellationToken = default);

    Task HeartbeatAsync(
        Guid installationId,
        InstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default);

    Task<Installation?> GetAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Installation?> FindByKeyAsync(Guid installationKey, CancellationToken cancellationToken = default);

    Task<bool> ValidateCredentialAsync(
        Guid installationKey,
        string credential,
        CancellationToken cancellationToken = default);

    Task RevokeCredentialAsync(Guid installationId, CancellationToken cancellationToken = default);

    Task<string> RotateCredentialAsync(Guid installationId, CancellationToken cancellationToken = default);
}
