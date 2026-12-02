namespace UMBFY.Umbraco.ContentStudio.Inventory.Models;

public sealed class ContentInventoryQuery
{
    public const int DefaultTake = 25;
    public const int MaxTake = 100;
    public const int MaxScan = 10_000;

    public int Skip { get; init; }

    public int Take { get; init; } = DefaultTake;

    public string? Search { get; init; }

    public Guid? SiteRootKey { get; init; }

    public string? Culture { get; init; }

    public string? DocumentTypeAlias { get; init; }

    public string? PublicationStatus { get; init; }

    public int NormalizedSkip => Math.Max(0, Skip);

    public int NormalizedTake => Math.Clamp(Take <= 0 ? DefaultTake : Take, 1, MaxTake);
}

public sealed class ContentInventoryPage
{
    public required IReadOnlyList<ContentInventoryItem> Items { get; init; }

    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }

    public required bool Truncated { get; init; }

    public required int Scanned { get; init; }
}

public sealed class ContentInventoryItem
{
    public required Guid Key { get; init; }

    public required string Name { get; init; }

    public required string DocumentTypeAlias { get; init; }

    public string? DocumentTypeName { get; init; }

    public Guid? ParentKey { get; init; }

    public Guid? SiteRootKey { get; init; }

    public string? Culture { get; init; }

    public IReadOnlyList<string> AvailableCultures { get; init; } = [];

    public required string PublicationStatus { get; init; }

    public required DateTimeOffset UpdateDate { get; init; }

    public string? PublishedUrl { get; init; }

    public string? Path { get; init; }
}

public static class PublicationStatuses
{
    public const string Published = "published";
    public const string Draft = "draft";
    public const string Unpublished = "unpublished";
}
