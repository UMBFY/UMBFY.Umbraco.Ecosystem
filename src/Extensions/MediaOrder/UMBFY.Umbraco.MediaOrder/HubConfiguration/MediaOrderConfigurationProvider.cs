using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.MediaOrder.HubConfiguration;

public sealed class MediaOrderConfigurationProvider : IUmbfyPackageConfigurationProvider
{
    private readonly IOptionsMonitor<MediaOrderOptions> _options;
    private readonly UmbfyOptionsOverrideStore<MediaOrderOptions> _overrideStore;
    private readonly IOptionsMonitorCache<MediaOrderOptions> _cache;
    private readonly IValidateOptions<MediaOrderOptions> _validator;

    public MediaOrderConfigurationProvider(
        IOptionsMonitor<MediaOrderOptions> options,
        UmbfyOptionsOverrideStore<MediaOrderOptions> overrideStore,
        IOptionsMonitorCache<MediaOrderOptions> cache,
        IValidateOptions<MediaOrderOptions> validator)
    {
        _options = options;
        _overrideStore = overrideStore;
        _cache = cache;
        _validator = validator;
    }

    public string PackageId => MediaOrderConstants.PackageId;

    public bool HasConfiguration => true;

    public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default)
    {
        UmbfyPackageConfigurationDefinition definition = new()
        {
            PackageId = PackageId,
            Title = "Media Order",
            Description = "Configure media library sorting, feature flags, and indexing limits.",
            Categories =
            [
                new UmbfyConfigurationCategory
                {
                    Id = "general",
                    Name = "General",
                    Description = "Default media library sorting behaviour.",
                    Fields =
                    [
                        new UmbfyConfigurationField
                        {
                            Key = "defaultSortField",
                            Label = "Default sort field",
                            Type = UmbfyConfigurationFieldType.Select,
                            Required = true,
                            Options =
                            [
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Name, "Name"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.CreateDate, "Upload Date"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.UpdateDate, "Last Modified"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.FileSize, "File Size"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Width, "Width (index)"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Height, "Height (index)"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Resolution, "Resolution (index)"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Extension, "File Type (index)"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.MediaType, "Media Type (index)"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.Manual, "Manual (index)"),
                            ],
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "defaultSortDirection",
                            Label = "Default sort direction",
                            Type = UmbfyConfigurationFieldType.Select,
                            Required = true,
                            Options =
                            [
                                new UmbfyConfigurationSelectOption(MediaOrderSortDirection.Ascending, "Ascending"),
                                new UmbfyConfigurationSelectOption(MediaOrderSortDirection.Descending, "Descending"),
                            ],
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "rememberUserChoice",
                            Label = "Remember user sort choice",
                            Type = UmbfyConfigurationFieldType.Boolean,
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "maxPageSize",
                            Label = "Max page size",
                            Type = UmbfyConfigurationFieldType.Integer,
                            Required = true,
                            Min = 1,
                            Max = 200,
                        },
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "features",
                    Name = "Features",
                    Description = "Toggle Media Order V2 modules.",
                    Fields =
                    [
                        Bool("folderPreferencesEnabled", "Folder preferences"),
                        Bool("advancedFiltersEnabled", "Advanced filters"),
                        Bool("favoritesEnabled", "Favorites"),
                        Bool("smartCollectionsEnabled", "Smart collections"),
                        Bool("duplicateDetectionEnabled", "Duplicate detection"),
                        Bool("metadataIndexingEnabled", "Metadata indexing"),
                        Bool("insightsEnabled", "Insights"),
                        Bool("contentGuardIntegrationEnabled", "Content Guard integration"),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "limits",
                    Name = "Limits",
                    Description = "Batch, hashing, and indexing bounds.",
                    Fields =
                    [
                        Int("maxBatchSize", "Max batch size", 1, 500),
                        Int("hashingConcurrency", "Hashing concurrency", 1, 8),
                        Int("indexBatchSize", "Index batch size", 1, 500),
                        new UmbfyConfigurationField
                        {
                            Key = "largeFileThresholdBytes",
                            Label = "Large file threshold (bytes)",
                            Description =
                                "Integer bytes for Hub (default 10 MiB). Larger values can be set via appsettings as a long.",
                            Type = UmbfyConfigurationFieldType.Integer,
                            Required = true,
                            Min = 0,
                            // Hub Integer Max is int; keep within JSON-safe integer range for the UI.
                            Max = int.MaxValue,
                        },
                    ],
                },
            ],
        };

        return Task.FromResult(definition);
    }

    public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default)
    {
        MediaOrderOptions current = _options.CurrentValue;
        return Task.FromResult(new UmbfyPackageConfigurationValue
        {
            PackageId = PackageId,
            Values = new Dictionary<string, object?>
            {
                ["defaultSortField"] = current.DefaultSortField,
                ["defaultSortDirection"] = current.DefaultSortDirection,
                ["rememberUserChoice"] = current.RememberUserChoice,
                ["maxPageSize"] = current.MaxPageSize,
                ["folderPreferencesEnabled"] = current.FolderPreferencesEnabled,
                ["advancedFiltersEnabled"] = current.AdvancedFiltersEnabled,
                ["favoritesEnabled"] = current.FavoritesEnabled,
                ["smartCollectionsEnabled"] = current.SmartCollectionsEnabled,
                ["duplicateDetectionEnabled"] = current.DuplicateDetectionEnabled,
                ["metadataIndexingEnabled"] = current.MetadataIndexingEnabled,
                ["insightsEnabled"] = current.InsightsEnabled,
                ["contentGuardIntegrationEnabled"] = current.ContentGuardIntegrationEnabled,
                ["maxBatchSize"] = current.MaxBatchSize,
                ["hashingConcurrency"] = current.HashingConcurrency,
                ["indexBatchSize"] = current.IndexBatchSize,
                // Keep as integer-compatible value for Hub JSON; clamp to Int64 range used by options.
                ["largeFileThresholdBytes"] = current.LargeFileThresholdBytes,
            },
        });
    }

    public Task<UmbfyConfigurationValidationResult> ValidateAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default)
    {
        MediaOrderOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        if (result.Succeeded)
        {
            return Task.FromResult(UmbfyConfigurationValidationResult.Success());
        }

        return Task.FromResult(UmbfyConfigurationValidationResult.Failure(
            (result.Failures ?? []).Select(failure => new UmbfyConfigurationValidationError("general", failure)).ToArray()));
    }

    public Task SaveAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default)
    {
        MediaOrderOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Failures ?? []));
        }

        _overrideStore.Set(candidate);
        _cache.TryRemove(Options.DefaultName);
        return Task.CompletedTask;
    }

    private static MediaOrderOptions Map(IReadOnlyDictionary<string, object?> values, MediaOrderOptions fallback) =>
        new()
        {
            DefaultSortField = ReadString(values, "defaultSortField") ?? fallback.DefaultSortField,
            DefaultSortDirection = ReadString(values, "defaultSortDirection") ?? fallback.DefaultSortDirection,
            RememberUserChoice = ReadBool(values, "rememberUserChoice") ?? fallback.RememberUserChoice,
            MaxPageSize = ReadInt(values, "maxPageSize") ?? fallback.MaxPageSize,
            FolderPreferencesEnabled = ReadBool(values, "folderPreferencesEnabled") ?? fallback.FolderPreferencesEnabled,
            AdvancedFiltersEnabled = ReadBool(values, "advancedFiltersEnabled") ?? fallback.AdvancedFiltersEnabled,
            FavoritesEnabled = ReadBool(values, "favoritesEnabled") ?? fallback.FavoritesEnabled,
            SmartCollectionsEnabled = ReadBool(values, "smartCollectionsEnabled") ?? fallback.SmartCollectionsEnabled,
            DuplicateDetectionEnabled = ReadBool(values, "duplicateDetectionEnabled") ?? fallback.DuplicateDetectionEnabled,
            MetadataIndexingEnabled = ReadBool(values, "metadataIndexingEnabled") ?? fallback.MetadataIndexingEnabled,
            InsightsEnabled = ReadBool(values, "insightsEnabled") ?? fallback.InsightsEnabled,
            ContentGuardIntegrationEnabled =
                ReadBool(values, "contentGuardIntegrationEnabled") ?? fallback.ContentGuardIntegrationEnabled,
            MaxBatchSize = ReadInt(values, "maxBatchSize") ?? fallback.MaxBatchSize,
            HashingConcurrency = ReadInt(values, "hashingConcurrency") ?? fallback.HashingConcurrency,
            IndexBatchSize = ReadInt(values, "indexBatchSize") ?? fallback.IndexBatchSize,
            LargeFileThresholdBytes = ReadLong(values, "largeFileThresholdBytes") ?? fallback.LargeFileThresholdBytes,
            MaxIndexedFileSizeBytes = fallback.MaxIndexedFileSizeBytes,
        };

    private static UmbfyConfigurationField Bool(string key, string label) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Boolean };

    private static UmbfyConfigurationField Int(string key, string label, int min, int max) =>
        new()
        {
            Key = key,
            Label = label,
            Type = UmbfyConfigurationFieldType.Integer,
            Required = true,
            Min = min,
            Max = max,
        };

    private static string? ReadString(IReadOnlyDictionary<string, object?> values, string key) =>
        values.TryGetValue(key, out object? value) ? value?.ToString() : null;

    private static bool? ReadBool(IReadOnlyDictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out object? value) || value is null)
        {
            return null;
        }

        return value switch
        {
            bool b => b,
            string s when bool.TryParse(s, out bool parsed) => parsed,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.True } => true,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.False } => false,
            _ => null,
        };
    }

    private static int? ReadInt(IReadOnlyDictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out object? value) || value is null)
        {
            return null;
        }

        return value switch
        {
            int i => i,
            long l => (int)l,
            double d => (int)d,
            string s when int.TryParse(s, out int parsed) => parsed,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } el => el.GetInt32(),
            _ => null,
        };
    }

    private static long? ReadLong(IReadOnlyDictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out object? value) || value is null)
        {
            return null;
        }

        return value switch
        {
            long l => l,
            int i => i,
            double d => (long)d,
            string s when long.TryParse(s, out long parsed) => parsed,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } el => el.TryGetInt64(out long parsed)
                ? parsed
                : (long)el.GetDouble(),
            _ => null,
        };
    }
}
