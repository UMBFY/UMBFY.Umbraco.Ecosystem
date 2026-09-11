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
}
