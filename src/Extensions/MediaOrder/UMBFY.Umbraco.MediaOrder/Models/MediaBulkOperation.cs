namespace UMBFY.Umbraco.MediaOrder.Models;

/// <summary>Supported bulk rename naming patterns.</summary>
public enum MediaRenamePattern
{
    /// <summary><c>product-{number}</c></summary>
    Product = 0,

    /// <summary><c>campaign-{date}-{number}</c></summary>
    Campaign = 1,

    /// <summary><c>{originalName}-{number}</c></summary>
    OriginalNameNumber = 2,
}

public sealed class MediaRenameRequest
{
    public required IReadOnlyList<Guid> MediaKeys { get; init; }

    public MediaRenamePattern Pattern { get; init; } = MediaRenamePattern.OriginalNameNumber;

    public int StartNumber { get; init; } = 1;

    public int NumberPadding { get; init; } = 3;

    /// <summary>Date token used by <see cref="MediaRenamePattern.Campaign"/>; defaults to today (UTC).</summary>
    public DateTime? CampaignDate { get; init; }
}

public sealed class MediaRenamePreviewItem
{
    public required Guid MediaKey { get; init; }

    public required string OriginalName { get; init; }

    public required string ProposedName { get; init; }

    public bool Authorized { get; init; } = true;
}

public sealed class MediaBulkItemResult
{
    public required Guid MediaKey { get; init; }

    public required bool Success { get; init; }

    public string? ErrorCode { get; init; }

    public string? Detail { get; init; }
}

public sealed class MediaBulkOperationResult
{
    public required Guid OperationKey { get; init; }

    public required string OperationType { get; init; }

    public required string Status { get; init; }

    public required int TotalCount { get; init; }

    public required int SuccessCount { get; init; }

    public required int FailureCount { get; init; }

    public string? Summary { get; init; }

    public required IReadOnlyList<MediaBulkItemResult> Items { get; init; }
}

public static class MediaBulkOperationType
{
    public const string Rename = "Rename";
    public const string FavoriteAdd = "FavoriteAdd";
    public const string FavoriteRemove = "FavoriteRemove";
    public const string Move = "Move";
}
