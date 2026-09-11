using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Ratings;

namespace UMBFY.Umbraco.Hub.Services;

/// <summary>Upserts local 1–5 star ratings per user+package.</summary>
public sealed class UmbfyRatingService
{
    private const int MaxCommentLength = 2000;

    private readonly IUmbfyRatingStore _store;
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IUmbfyEcosystemClient _ecosystemClient;
    private readonly ILogger<UmbfyRatingService> _logger;

    public UmbfyRatingService(
        IUmbfyRatingStore store,
        IUmbfyPackageRegistry registry,
        IUmbfyEcosystemClient ecosystemClient,
        ILogger<UmbfyRatingService> logger)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _ecosystemClient = ecosystemClient ?? throw new ArgumentNullException(nameof(ecosystemClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<UmbfyRatingUpsertResult> UpsertAsync(
        string packageId,
        string localUserKey,
        int stars,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        if (!UmbfyPackageId.IsValid(packageId))
        {
            return UmbfyRatingUpsertResult.Invalid(["PackageId is invalid."]);
        }

        UmbfyPackageInfo? package = _registry.GetById(packageId);
        if (package is null)
        {
            return UmbfyRatingUpsertResult.Invalid(["PackageId is not registered."]);
        }

        if (stars is < 1 or > 5)
        {
            return UmbfyRatingUpsertResult.Invalid(["Stars must be between 1 and 5."]);
        }

        if (string.IsNullOrWhiteSpace(localUserKey))
        {
            return UmbfyRatingUpsertResult.Invalid(["LocalUserKey is required."]);
        }

        if (comment is { Length: > MaxCommentLength })
        {
            return UmbfyRatingUpsertResult.Invalid([$"Comment must be at most {MaxCommentLength} characters."]);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        UmbfyPackageRating? existing = await _store.GetAsync(package.Id, localUserKey, cancellationToken).ConfigureAwait(false);
        var rating = new UmbfyPackageRating
        {
            PackageId = package.Id,
            PackageVersion = package.Version,
            Stars = stars,
            Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim(),
            LocalUserKey = localUserKey,
            CreatedUtc = existing?.CreatedUtc ?? now,
            UpdatedUtc = now,
        };

        await _store.UpsertAsync(rating, cancellationToken).ConfigureAwait(false);

        UmbfySubmissionResult remote;
        try
        {
            remote = await _ecosystemClient.SubmitRatingAsync(rating, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Ecosystem rating client threw unexpectedly.");
            remote = UmbfySubmissionResult.RemoteUnavailable("Remote Ecosystem client failed.");
        }

        return UmbfyRatingUpsertResult.Ok(rating, remote);
    }

    public Task<UmbfyPackageRating?> GetAsync(
        string packageId,
        string localUserKey,
        CancellationToken cancellationToken = default) =>
        _store.GetAsync(packageId, localUserKey, cancellationToken);
}

public sealed class UmbfyRatingUpsertResult
{
    public bool IsValid { get; init; }

    public IReadOnlyList<string> Errors { get; init; } = [];

    public UmbfyPackageRating? Rating { get; init; }

    public UmbfySubmissionResult? EcosystemResult { get; init; }

    public static UmbfyRatingUpsertResult Invalid(IReadOnlyList<string> errors) =>
        new() { IsValid = false, Errors = errors };

    public static UmbfyRatingUpsertResult Ok(UmbfyPackageRating rating, UmbfySubmissionResult ecosystem) =>
        new()
        {
            IsValid = true,
            Rating = rating,
            EcosystemResult = ecosystem,
        };
}
