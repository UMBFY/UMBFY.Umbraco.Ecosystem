namespace UMBFY.Umbraco.MediaOrder.Models;

public sealed class MediaQueryRequest
{
    public Guid? FolderKey { get; init; }

    public bool IncludeDescendants { get; init; }

    public string? Search { get; init; }

    public string? SortField { get; init; }

    public string? SortDirection { get; init; }

    public int Skip { get; init; }

    public int Take { get; init; } = 25;

    public IReadOnlyList<string>? MediaTypeAliases { get; init; }

    public IReadOnlyList<string>? Extensions { get; init; }

    public IReadOnlyList<string>? MimeTypes { get; init; }

    public long? MinFileSizeBytes { get; init; }

    public long? MaxFileSizeBytes { get; init; }

    public DateTime? CreatedAfterUtc { get; init; }

    public DateTime? CreatedBeforeUtc { get; init; }

    public DateTime? UpdatedAfterUtc { get; init; }

    public DateTime? UpdatedBeforeUtc { get; init; }

    public int? MinWidth { get; init; }

    public int? MaxWidth { get; init; }

    public int? MinHeight { get; init; }

    public int? MaxHeight { get; init; }

    public MediaAspectRatioFilter? AspectRatio { get; init; }

    public bool? AnimatedOnly { get; init; }

    public bool? MissingMetadataOnly { get; init; }

    public bool? ExactDuplicatesOnly { get; init; }

    public bool? PotentiallyUnusedOnly { get; init; }

    public bool? FavoritesOnly { get; init; }

    public string? SmartCollection { get; init; }

    /// <summary>Only media created by this Smart Folder Import operation.</summary>
    public Guid? ImportOperationKey { get; init; }

    /// <summary>Only media whose last indexing attempt failed.</summary>
    public bool? IndexFailedOnly { get; init; }
}

public enum MediaAspectRatioFilter
{
    Landscape = 1,
    Portrait = 2,
    Square = 3,
}

public sealed class MediaQueryResult
{
    public required IReadOnlyList<MediaQueryItem> Items { get; init; }

    public required long Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}

public sealed class MediaQueryItem
{
    public required Guid MediaKey { get; init; }

    public required string Name { get; init; }

    public required string MediaTypeAlias { get; init; }

    public string? Extension { get; init; }

    public string? MimeType { get; init; }

    public long? FileSizeBytes { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public DateTime CreateDateUtc { get; init; }

    public DateTime UpdateDateUtc { get; init; }

    public Guid? ParentKey { get; init; }

    public bool IsFavorite { get; init; }

    public string? ContentHash { get; init; }

    public int DuplicateCount { get; init; }

    public string IndexStatus { get; init; } = "Indexed";
}
