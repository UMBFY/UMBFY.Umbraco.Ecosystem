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
            Description = "Configure media library sorting behaviour and list defaults.",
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
                                new UmbfyConfigurationSelectOption(MediaOrderSortField.FileSize, "File Size"),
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
                            Max = 100,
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
}
