namespace UMBFY.Umbraco.MediaOrder;

public sealed class MediaOrderOptions
{
    public const string SectionName = "UMBFY:MediaOrder";

    public string DefaultSortField { get; set; } = MediaOrderSortField.CreateDate;

    public string DefaultSortDirection { get; set; } = MediaOrderSortDirection.Descending;

    public bool RememberUserChoice { get; set; } = true;

    public bool FolderPreferencesEnabled { get; set; } = true;

    public bool AdvancedFiltersEnabled { get; set; } = true;

    public bool FavoritesEnabled { get; set; } = true;

    public bool SmartCollectionsEnabled { get; set; } = true;

    public bool DuplicateDetectionEnabled { get; set; } = true;

    public bool MetadataIndexingEnabled { get; set; } = true;

    public bool InsightsEnabled { get; set; } = true;

    public bool ContentGuardIntegrationEnabled { get; set; } = true;

    public int MaxPageSize { get; set; } = 100;

    public int MaxBatchSize { get; set; } = 100;

    public int HashingConcurrency { get; set; } = 2;

    /// <summary>Skip hashing files larger than this (bytes). 0 = no limit.</summary>
    public long MaxIndexedFileSizeBytes { get; set; } = 100L * 1024 * 1024;

    public long LargeFileThresholdBytes { get; set; } = 10L * 1024 * 1024;

    public int IndexBatchSize { get; set; } = 50;
}
