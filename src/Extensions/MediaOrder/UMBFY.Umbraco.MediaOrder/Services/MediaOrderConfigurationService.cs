using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.ViewModels;
using Umbraco.Cms.Infrastructure.Persistence;

namespace UMBFY.Umbraco.MediaOrder.Services;

public interface IMediaOrderConfigurationService
{
    MediaOrderConfigurationResponse GetConfiguration();
}

public sealed class MediaOrderConfigurationService : IMediaOrderConfigurationService
{
    private readonly MediaOrderOptions _options;
    private readonly bool _sqlite;

    public MediaOrderConfigurationService(IOptions<MediaOrderOptions> options)
        : this(options, null)
    {
    }

    public MediaOrderConfigurationService(IOptions<MediaOrderOptions> options, IUmbracoDatabaseFactory? databaseFactory)
    {
        _options = options.Value;
        _sqlite = databaseFactory?.ProviderName?.Contains("Sqlite", StringComparison.OrdinalIgnoreCase) == true;
    }

    /// <summary>
    /// SQLite has a single writer; parallel uploads only queue up behind it and, at volume, starve Umbraco's own
    /// background tasks. One upload at a time keeps large imports steady there.
    /// </summary>
    private int UploadConcurrency => _sqlite ? 1 : _options.ImportUploadConcurrency;

    public MediaOrderConfigurationResponse GetConfiguration() =>
        new()
        {
            DefaultSortField = MediaOrderSortField.IsAllowed(_options.DefaultSortField)
                ? _options.DefaultSortField
                : MediaOrderSortField.CreateDate,
            DefaultSortDirection = MediaOrderSortDirection.IsAllowed(_options.DefaultSortDirection)
                ? _options.DefaultSortDirection
                : MediaOrderSortDirection.Descending,
            RememberUserChoice = _options.RememberUserChoice,
            SortOptions = BuildSortOptions(),
            Features = new MediaOrderFeatureFlagsResponse
            {
                FolderPreferences = _options.FolderPreferencesEnabled,
                AdvancedFilters = _options.AdvancedFiltersEnabled,
                Favorites = _options.FavoritesEnabled,
                SmartCollections = _options.SmartCollectionsEnabled,
                DuplicateDetection = _options.DuplicateDetectionEnabled,
                MetadataIndexing = _options.MetadataIndexingEnabled,
                Insights = _options.InsightsEnabled,
                ContentGuardIntegration = _options.ContentGuardIntegrationEnabled,
                FolderImport = _options.FolderImportEnabled,
            },
            Limits = new MediaOrderLimitsResponse
            {
                MaxPageSize = _options.MaxPageSize,
                MaxBatchSize = _options.MaxBatchSize,
                LargeFileThresholdBytes = _options.LargeFileThresholdBytes,
                MaxImportFiles = _options.MaxImportFiles,
                MaxImportFolders = _options.MaxImportFolders,
                MaxImportDepth = _options.MaxImportDepth,
                ImportUploadConcurrency = UploadConcurrency,
            },
        };

    private IReadOnlyList<MediaOrderSortOptionResponse> BuildSortOptions()
    {
        var options = new List<MediaOrderSortOptionResponse>
        {
            Sort(MediaOrderSortField.Name, "Name", MediaOrderSortDirection.Ascending),
            Sort(MediaOrderSortField.CreateDate, "Upload Date", MediaOrderSortDirection.Descending),
            Sort(MediaOrderSortField.UpdateDate, "Last Modified", MediaOrderSortDirection.Descending),
            Sort(MediaOrderSortField.FileSize, "File Size", MediaOrderSortDirection.Descending),
        };

        // Index-backed sort fields are only offered when the metadata index is enabled.
        if (_options.MetadataIndexingEnabled)
        {
            options.Add(Sort(MediaOrderSortField.Width, "Width", MediaOrderSortDirection.Descending, requiresIndex: true));
            options.Add(Sort(MediaOrderSortField.Height, "Height", MediaOrderSortDirection.Descending, requiresIndex: true));
            options.Add(Sort(MediaOrderSortField.Resolution, "Resolution", MediaOrderSortDirection.Descending, requiresIndex: true));
            options.Add(Sort(MediaOrderSortField.Extension, "File Type", MediaOrderSortDirection.Ascending, requiresIndex: true));
            options.Add(Sort(MediaOrderSortField.MediaType, "Media Type", MediaOrderSortDirection.Ascending, requiresIndex: true));
            options.Add(Sort(MediaOrderSortField.Manual, "Manual (Sort Order)", MediaOrderSortDirection.Ascending, requiresIndex: true));
        }

        return options;
    }

    private static MediaOrderSortOptionResponse Sort(
        string field,
        string label,
        string defaultDirection,
        bool requiresIndex = false) =>
        new()
        {
            Field = field,
            Label = label,
            DefaultDirection = defaultDirection,
            RequiresIndex = requiresIndex,
        };
}
