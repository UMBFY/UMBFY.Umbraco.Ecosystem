using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>Application service over the local environment registry.</summary>
public sealed class EnvironmentRegistryService
{
    private readonly IEnvironmentRegistry _registry;

    public EnvironmentRegistryService(IEnvironmentRegistry registry)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
    }

    public Task<IReadOnlyList<ManagedEnvironment>> ListAsync(CancellationToken cancellationToken = default) =>
        _registry.GetAllAsync(cancellationToken);

    public Task<ManagedEnvironment?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _registry.GetByIdAsync(id, cancellationToken);

    public Task<ManagedEnvironment> RegisterLocalAsync(
        EnvironmentRegistrationRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default) =>
        _registry.RegisterAsync(request, actor, cancellationToken);
}
