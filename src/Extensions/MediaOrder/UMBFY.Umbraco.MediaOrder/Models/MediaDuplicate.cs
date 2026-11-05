namespace UMBFY.Umbraco.MediaOrder.Models;

public sealed class MediaDuplicateGroup
{
    public required string ContentHash { get; init; }

    public required int Count { get; init; }

    public required long TotalBytes { get; init; }

    /// <summary>Bytes that could be reclaimed by keeping a single copy of the group.</summary>
    public required long ReclaimableBytes { get; init; }

    public required IReadOnlyList<MediaQueryItem> Items { get; init; }
}

public sealed class MediaDuplicateReport
{
    public required IReadOnlyList<MediaDuplicateGroup> Groups { get; init; }

    public required long TotalGroups { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}
