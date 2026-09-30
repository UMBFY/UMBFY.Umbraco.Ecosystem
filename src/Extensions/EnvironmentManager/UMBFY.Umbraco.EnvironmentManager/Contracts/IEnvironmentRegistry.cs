using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Local registry of environment metadata. Does not talk to remote environments.</summary>
public interface IEnvironmentRegistry
{
    Task<IReadOnlyList<ManagedEnvironment>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<ManagedEnvironment> RegisterAsync(
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<ManagedEnvironment?> UpdateLocalMetadataAsync(
        Guid id,
        string name,
        EnvironmentType type,
        Uri? endpoint,
        bool isEnabled,
        string? actor = null,
        CancellationToken cancellationToken = default);
}
