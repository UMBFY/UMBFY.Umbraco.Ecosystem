namespace UMBFY.Umbraco.Shared.Ratings;

/// <summary>Local per-user package rating (1–5 stars). No fake aggregates.</summary>
public sealed class UmbfyPackageRating
{
    public required string PackageId { get; init; }

    public string? PackageVersion { get; init; }

    public required int Stars { get; init; }

    public string? Comment { get; init; }

    public required string LocalUserKey { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }

    public DateTimeOffset UpdatedUtc { get; init; }
}
