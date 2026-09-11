using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IRatingService
{
    Task<Rating> UpsertAsync(
        Guid installationId,
        string packageId,
        RatingUpsertRequest request,
        CancellationToken cancellationToken = default);

    Task<Rating?> GetAsync(
        Guid installationId,
        string packageId,
        string userKeyHash,
        CancellationToken cancellationToken = default);

    Task<RatingAggregate> GetAggregateAsync(
        string packageId,
        CancellationToken cancellationToken = default);
}
