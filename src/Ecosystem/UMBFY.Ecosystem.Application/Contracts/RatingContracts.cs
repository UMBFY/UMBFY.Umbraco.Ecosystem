namespace UMBFY.Ecosystem.Application.Contracts;

public sealed class RatingUpsertRequest
{
    public required string UserKeyHash { get; init; }

    public required int Score { get; init; }

    public string? Comment { get; init; }
}

public sealed class RatingAggregate
{
    public required string PackageId { get; init; }

    public int Count { get; init; }

    public double? AverageScore { get; init; }

    /// <summary>Counts for scores 1..5 (index 0 unused; use Distribution[1]..Distribution[5]).</summary>
    public int[] Distribution { get; init; } = new int[6];
}
