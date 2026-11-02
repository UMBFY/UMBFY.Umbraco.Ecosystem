using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Setup;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

public sealed class SetupStateService : ISetupStateService
{
    private readonly ISetupStateStore _store;

    public SetupStateService(ISetupStateStore store)
    {
        _store = Ensure.NotNull(store, nameof(store));
    }

    public Task<SetupState> GetAsync(CancellationToken cancellationToken = default) =>
        _store.GetAsync(cancellationToken);

    public async Task<SetupState> SaveAsync(
        IEnumerable<SetupStep> completedSteps,
        CancellationToken cancellationToken = default)
    {
        SetupState current = await _store.GetAsync(cancellationToken).ConfigureAwait(false);
        SetupState next = current.WithSteps(completedSteps, DateTimeOffset.UtcNow);
        return await _store.SaveAsync(next, cancellationToken).ConfigureAwait(false);
    }
}
