namespace UMBFY.Umbraco.MediaOrder.ViewModels;

public sealed class MediaOrderConfigurationResponse
{
    public required string DefaultSortField { get; init; }

    public required string DefaultSortDirection { get; init; }

    public required bool RememberUserChoice { get; init; }

    public required IReadOnlyList<MediaOrderSortOptionResponse> SortOptions { get; init; }

    public required MediaOrderFeatureFlagsResponse Features { get; init; }

    public required MediaOrderLimitsResponse Limits { get; init; }
}

public sealed class MediaOrderSortOptionResponse
{
    public required string Field { get; init; }

    public required string Label { get; init; }

    public required string DefaultDirection { get; init; }

    /// <summary>True when correct server-side ordering requires the metadata index.</summary>
    public bool RequiresIndex { get; init; }
}

public sealed class MediaOrderFeatureFlagsResponse
{
    public required bool FolderPreferences { get; init; }

    public required bool AdvancedFilters { get; init; }

    public required bool Favorites { get; init; }

    public required bool SmartCollections { get; init; }

    public required bool DuplicateDetection { get; init; }

    public required bool MetadataIndexing { get; init; }

    public required bool Insights { get; init; }

    public required bool ContentGuardIntegration { get; init; }

    public bool FolderImport { get; init; }
}

public sealed class MediaOrderLimitsResponse
{
    public required int MaxPageSize { get; init; }

    public required int MaxBatchSize { get; init; }

    public required long LargeFileThresholdBytes { get; init; }

    public int MaxImportFiles { get; init; }

    public int MaxImportFolders { get; init; }

    public int MaxImportDepth { get; init; }

    public int ImportUploadConcurrency { get; init; }
}
