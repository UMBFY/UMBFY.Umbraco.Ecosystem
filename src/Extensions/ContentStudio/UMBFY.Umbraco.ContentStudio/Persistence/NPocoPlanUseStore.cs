using System.Data.Common;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public sealed class NPocoPlanUseStore : IPlanUseStore
{
    private const string Uses = ContentStudioPersistenceConstants.PlanUseTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoPlanUseStore(IScopeProvider scopeProvider) =>
        _scopeProvider = scopeProvider ?? throw new ArgumentNullException(nameof(scopeProvider));

    public Task<IReadOnlyList<PlanUseDto>> GetAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(references);
        cancellationToken.ThrowIfCancellationRequested();
        if (references.Count == 0)
            return Task.FromResult<IReadOnlyList<PlanUseDto>>([]);
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyList<PlanUseDto>>(
            scope.Database.Fetch<PlanUseDto>($"SELECT * FROM {Uses} WHERE reference IN (@refs)", new { refs = references }));
    }

    public Task<IReadOnlyList<PlanUseDto>> ListOpenAsync(DateTime usedSinceUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult<IReadOnlyList<PlanUseDto>>(
            scope.Database.Fetch<PlanUseDto>(
                $"SELECT * FROM {Uses} WHERE state = @0 OR settled = @1 OR (state = @2 AND updatedUtc >= @3)",
                PlanUseStates.Held, false, PlanUseStates.Used, usedSinceUtc));
    }

    public Task SaveAsync(PlanUseDto use, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(use);
        cancellationToken.ThrowIfCancellationRequested();
        if (Replace(use) == 0)
        {
            try
            {
                using IScope scope = _scopeProvider.CreateWriteScope();
                scope.Database.Insert(use);
                scope.Complete();
            }
            catch (DbException) when (Replace(use) == 1)
            {
                // The same page was asked for twice at the same moment.
            }
        }

        return Task.CompletedTask;
    }

    public Task<bool> TryUpdateAsync(
        PlanUseDto use, string state, bool settled, DateTime updatedUtc, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(use);
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int changed = scope.Database.Execute(
            $"UPDATE {Uses} SET state = @0, settled = @1, updatedUtc = @2 WHERE reference = @3 AND jobId = @4 AND state = @5",
            state, settled, updatedUtc, use.Reference, use.JobId, use.State);
        scope.Complete();
        return Task.FromResult(changed == 1);
    }

    private int Replace(PlanUseDto use)
    {
        using IScope scope = _scopeProvider.CreateWriteScope();
        int changed = scope.Database.Execute(
            $"UPDATE {Uses} SET jobId = @0, state = @1, settled = @2, updatedUtc = @3 WHERE reference = @4",
            use.JobId, use.State, use.Settled, use.UpdatedUtc, use.Reference);
        scope.Complete();
        return changed;
    }
}
