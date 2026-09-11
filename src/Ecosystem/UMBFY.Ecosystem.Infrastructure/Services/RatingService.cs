using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class RatingService : IRatingService
{
    private readonly EcosystemDbContext _db;

    public RatingService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<Rating> UpsertAsync(
        Guid installationId,
        string packageId,
        RatingUpsertRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        Rating.ValidateScore(request.Score);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.UserKeyHash);

        Installation installation = await _db.Installations
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        bool packageExists = await _db.CatalogPackages
            .AsNoTracking()
            .AnyAsync(x => x.PackageId == packageId, cancellationToken)
            .ConfigureAwait(false);
        if (!packageExists)
        {
            throw new InvalidOperationException($"Unknown package '{packageId}'.");
        }

        string? comment = NormalizeComment(request.Comment);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Rating? existing = await _db.Ratings
            .FirstOrDefaultAsync(
                x => x.InstallationId == installationId
                    && x.PackageId == packageId
                    && x.UserKeyHash == request.UserKeyHash,
                cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            existing = new Rating
            {
                Id = Guid.NewGuid(),
                InstallationId = installationId,
                OrganizationId = installation.OrganizationId,
                PackageId = packageId.Trim(),
                UserKeyHash = request.UserKeyHash.Trim(),
                Score = request.Score,
                Comment = comment,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Ratings.Add(existing);
        }
        else
        {
            existing.SetScore(request.Score, now);
            existing.Comment = comment;
            existing.OrganizationId = installation.OrganizationId;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return existing;
    }

    public Task<Rating?> GetAsync(
        Guid installationId,
        string packageId,
        string userKeyHash,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(userKeyHash);
        return _db.Ratings.AsNoTracking().FirstOrDefaultAsync(
            x => x.InstallationId == installationId
                && x.PackageId == packageId
                && x.UserKeyHash == userKeyHash,
            cancellationToken);
    }

    public async Task<RatingAggregate> GetAggregateAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        List<int> scores = await _db.Ratings.AsNoTracking()
            .Where(x => x.PackageId == packageId)
            .Select(x => x.Score)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var distribution = new int[6];
        foreach (int score in scores)
        {
            if (score is >= 1 and <= 5)
            {
                distribution[score]++;
            }
        }

        return new RatingAggregate
        {
            PackageId = packageId,
            Count = scores.Count,
            AverageScore = scores.Count == 0 ? null : scores.Average(),
            Distribution = distribution,
        };
    }

    private static string? NormalizeComment(string? comment)
    {
        if (string.IsNullOrWhiteSpace(comment))
        {
            return null;
        }

        string trimmed = comment.Trim();
        return trimmed.Length <= 2000 ? trimmed : trimmed[..2000];
    }
}
