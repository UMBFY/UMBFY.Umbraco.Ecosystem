using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>The pages that count for a limited plan.</summary>
public interface IPlanUseStore
{
    Task<IReadOnlyList<PlanUseDto>> GetAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default);

    /// <summary>Held pages, pages that the portal must still hear about, and used pages changed since <paramref name="usedSinceUtc"/>.</summary>
    Task<IReadOnlyList<PlanUseDto>> ListOpenAsync(DateTime usedSinceUtc, CancellationToken cancellationToken = default);

    /// <summary>Adds the page or replaces what was known about it.</summary>
    Task SaveAsync(PlanUseDto use, CancellationToken cancellationToken = default);

    /// <summary>Changes the state only when nothing else did since <paramref name="use"/> was read.</summary>
    Task<bool> TryUpdateAsync(PlanUseDto use, string state, bool settled, DateTime updatedUtc, CancellationToken cancellationToken = default);
}
