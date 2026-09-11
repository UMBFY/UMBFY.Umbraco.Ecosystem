using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.ContentGuard.HubConfiguration;

public sealed class ContentGuardConfigurationProvider : IUmbfyPackageConfigurationProvider
{
    private readonly IOptionsMonitor<ContentGuardOptions> _options;
    private readonly UmbfyOptionsOverrideStore<ContentGuardOptions> _overrideStore;
    private readonly IOptionsMonitorCache<ContentGuardOptions> _cache;
    private readonly IValidateOptions<ContentGuardOptions> _validator;

    public ContentGuardConfigurationProvider(
        IOptionsMonitor<ContentGuardOptions> options,
        UmbfyOptionsOverrideStore<ContentGuardOptions> overrideStore,
        IOptionsMonitorCache<ContentGuardOptions> cache,
        IValidateOptions<ContentGuardOptions> validator)
    {
        _options = options;
        _overrideStore = overrideStore;
        _cache = cache;
        _validator = validator;
    }

    public string PackageId => ContentGuardConstants.PackageId;

    public bool HasConfiguration => true;

    public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default)
    {
        UmbfyConfigurationSelectOption[] policies =
        [
            new(nameof(SafeDeletePolicyMode.Warn), "Warn"),
            new(nameof(SafeDeletePolicyMode.RequireConfirmation), "Require confirmation"),
            new(nameof(SafeDeletePolicyMode.Block), "Block"),
        ];

        return Task.FromResult(new UmbfyPackageConfigurationDefinition
        {
            PackageId = PackageId,
            Title = "Content Guard",
            Description = "Configure dependency protection and validation.",
            Categories =
            [
                new UmbfyConfigurationCategory
                {
                    Id = "general",
                    Name = "General",
                    Fields = [Bool("enabled", "Enabled")],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "safeDelete",
                    Name = "Safe Delete",
                    Fields =
                    [
                        Bool("safeDelete.enabled", "Enabled"),
                        Select("safeDelete.policy", "Policy", policies),
                        Int("safeDelete.confirmationTtlSeconds", "Confirmation TTL (seconds)", 30, 3600),
                        Int("safeDelete.visibleTake", "Visible dependencies", 1, 100),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "publishGuard",
                    Name = "Publish Guard",
                    Fields =
                    [
                        Bool("publishGuard.enabled", "Enabled"),
                        Select("publishGuard.policy", "Policy", policies),
                        Int("publishGuard.confirmationTtlSeconds", "Confirmation TTL (seconds)", 30, 3600),
                        Int("publishGuard.visibleTake", "Visible dependencies", 1, 100),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "multilingual",
                    Name = "Multilingual",
                    Fields =
                    [
                        Bool("multilingual.enabled", "Enabled"),
                        Bool("multilingual.respectLanguageFallback", "Respect language fallback"),
                    ],
                },
            ],
        });
    }

    public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default)
    {
        ContentGuardOptions o = _options.CurrentValue;
        return Task.FromResult(new UmbfyPackageConfigurationValue
        {
            PackageId = PackageId,
            Values = new Dictionary<string, object?>
            {
                ["enabled"] = o.Enabled,
                ["safeDelete.enabled"] = o.SafeDelete.Enabled,
                ["safeDelete.policy"] = o.SafeDelete.Policy.ToString(),
                ["safeDelete.confirmationTtlSeconds"] = o.SafeDelete.ConfirmationTtlSeconds,
                ["safeDelete.visibleTake"] = o.SafeDelete.VisibleTake,
                ["publishGuard.enabled"] = o.PublishGuard.Enabled,
                ["publishGuard.policy"] = o.PublishGuard.Policy.ToString(),
                ["publishGuard.confirmationTtlSeconds"] = o.PublishGuard.ConfirmationTtlSeconds,
                ["publishGuard.visibleTake"] = o.PublishGuard.VisibleTake,
                ["multilingual.enabled"] = o.MultilingualValidation.Enabled,
                ["multilingual.respectLanguageFallback"] = o.MultilingualValidation.RespectLanguageFallback,
            },
        });
    }

    public Task<UmbfyConfigurationValidationResult> ValidateAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default)
    {
        ContentGuardOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        if (result.Succeeded)
        {
            return Task.FromResult(UmbfyConfigurationValidationResult.Success());
        }

        return Task.FromResult(UmbfyConfigurationValidationResult.Failure(
            (result.Failures ?? []).Select(f => new UmbfyConfigurationValidationError("general", f)).ToArray()));
    }

    public Task SaveAsync(UmbfyPackageConfigurationValue configuration, CancellationToken cancellationToken = default)
    {
        ContentGuardOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Failures ?? []));
        }

        _overrideStore.Set(candidate);
        _cache.TryRemove(Options.DefaultName);
        return Task.CompletedTask;
    }

    private static ContentGuardOptions Map(IReadOnlyDictionary<string, object?> values, ContentGuardOptions fallback) =>
        new()
        {
            Enabled = ReadBool(values, "enabled") ?? fallback.Enabled,
            SafeDelete = new SafeDeleteOptions
            {
                Enabled = ReadBool(values, "safeDelete.enabled") ?? fallback.SafeDelete.Enabled,
                Policy = ReadPolicy(values, "safeDelete.policy") ?? fallback.SafeDelete.Policy,
                ConfirmationTtlSeconds = ReadInt(values, "safeDelete.confirmationTtlSeconds") ?? fallback.SafeDelete.ConfirmationTtlSeconds,
                VisibleTake = ReadInt(values, "safeDelete.visibleTake") ?? fallback.SafeDelete.VisibleTake,
            },
            PublishGuard = new PublishGuardOptions
            {
                Enabled = ReadBool(values, "publishGuard.enabled") ?? fallback.PublishGuard.Enabled,
                Policy = ReadPolicy(values, "publishGuard.policy") ?? fallback.PublishGuard.Policy,
                ConfirmationTtlSeconds = ReadInt(values, "publishGuard.confirmationTtlSeconds") ?? fallback.PublishGuard.ConfirmationTtlSeconds,
                VisibleTake = ReadInt(values, "publishGuard.visibleTake") ?? fallback.PublishGuard.VisibleTake,
            },
            MultilingualValidation = new MultilingualValidationOptions
            {
                Enabled = ReadBool(values, "multilingual.enabled") ?? fallback.MultilingualValidation.Enabled,
                RespectLanguageFallback = ReadBool(values, "multilingual.respectLanguageFallback") ?? fallback.MultilingualValidation.RespectLanguageFallback,
            },
        };

    private static UmbfyConfigurationField Bool(string key, string label) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Boolean };

    private static UmbfyConfigurationField Select(string key, string label, UmbfyConfigurationSelectOption[] options) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Select, Required = true, Options = options };

    private static UmbfyConfigurationField Int(string key, string label, int min, int max) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Integer, Required = true, Min = min, Max = max };

    private static SafeDeletePolicyMode? ReadPolicy(IReadOnlyDictionary<string, object?> values, string key)
    {
        string? raw = values.TryGetValue(key, out object? value) ? value?.ToString() : null;
        return raw is not null && Enum.TryParse(raw, ignoreCase: true, out SafeDeletePolicyMode mode) ? mode : null;
    }

    private static bool? ReadBool(IReadOnlyDictionary<string, object?> values, string key)
    {
        if (!values.TryGetValue(key, out object? value) || value is null) return null;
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
        if (!values.TryGetValue(key, out object? value) || value is null) return null;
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
