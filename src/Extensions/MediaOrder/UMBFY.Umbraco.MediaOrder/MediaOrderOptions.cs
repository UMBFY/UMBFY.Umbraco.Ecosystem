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

    /// <summary>Smart Folder Import (upload a local folder and keep its hierarchy).</summary>
    public bool FolderImportEnabled { get; set; } = true;

    /// <summary>Maximum files in one folder import.</summary>
    public int MaxImportFiles { get; set; } = 1000;

    /// <summary>Maximum folders in one folder import.</summary>
    public int MaxImportFolders { get; set; } = 250;

    /// <summary>Maximum folder depth below the imported root.</summary>
    public int MaxImportDepth { get; set; } = 10;

    /// <summary>Parallel file uploads the backoffice runs during an import.</summary>
    public int ImportUploadConcurrency { get; set; } = 3;
}
