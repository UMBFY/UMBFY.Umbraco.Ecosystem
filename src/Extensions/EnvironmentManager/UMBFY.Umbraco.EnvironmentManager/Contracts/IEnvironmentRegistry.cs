using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Local registry of environment metadata and non-secret connection state.</summary>
public interface IEnvironmentRegistry
{
    Task<IReadOnlyList<ManagedEnvironment>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> GetByVerifiedRemoteIdentityAsync(
        string remoteIdentity,
        CancellationToken cancellationToken = default);

    Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> UpdateAsync(
        Guid id,
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> UpdateConnectionStateAsync(
        Guid id,
        EnvironmentConnectionState connection,
        string? actor = null,
        CancellationToken cancellationToken = default);
}
