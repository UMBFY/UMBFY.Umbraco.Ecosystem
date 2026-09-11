namespace UMBFY.Umbraco.Shared.Ratings;

/// <summary>Durable local store for Hub package ratings.</summary>
public interface IUmbfyRatingStore
{
    Task<UmbfyPackageRating?> GetAsync(string packageId, string localUserKey, CancellationToken cancellationToken = default);

    Task UpsertAsync(UmbfyPackageRating rating, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UmbfyPackageRating>> ListForPackageAsync(string packageId, CancellationToken cancellationToken = default);
}
