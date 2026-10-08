using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.HubConfiguration;

public sealed class EnvironmentManagerConfigurationProvider : IUmbfyPackageConfigurationProvider
{
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly UmbfyOptionsOverrideStore<EnvironmentManagerOptions> _overrideStore;
    private readonly IOptionsMonitorCache<EnvironmentManagerOptions> _cache;
    private readonly IValidateOptions<EnvironmentManagerOptions> _validator;

    public EnvironmentManagerConfigurationProvider(
        IOptionsMonitor<EnvironmentManagerOptions> options,
        UmbfyOptionsOverrideStore<EnvironmentManagerOptions> overrideStore,
        IOptionsMonitorCache<EnvironmentManagerOptions> cache,
        IValidateOptions<EnvironmentManagerOptions> validator)
    {
        _options = options;
        _overrideStore = overrideStore;
        _cache = cache;
        _validator = validator;
    }

    public string PackageId => EnvironmentManagerConstants.PackageId;

    public bool HasConfiguration => true;

    public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new UmbfyPackageConfigurationDefinition
        {
            PackageId = PackageId,
            Title = "Environment Manager",
            Description = "Configure Environment Manager foundation options. Remote mutation remains denied in ENV-00.",
            Categories =
            [
                new UmbfyConfigurationCategory
                {
                    Id = "general",
                    Name = "General",
                    Fields =
                    [
                        new UmbfyConfigurationField
                        {
                            Key = "enabled",
                            Label = "Enabled",
                            Type = UmbfyConfigurationFieldType.Boolean,
                        },
                    ],
                },
            ],
        });
    }

    public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default)
    {
        EnvironmentManagerOptions current = _options.CurrentValue;
        return Task.FromResult(new UmbfyPackageConfigurationValue
        {
            PackageId = PackageId,
            Values = new Dictionary<string, object?>
            {
                ["enabled"] = current.Enabled,
            },
        });
    }

    public Task<UmbfyConfigurationValidationResult> ValidateAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default)
    {
        EnvironmentManagerOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        return Task.FromResult(result.Succeeded
            ? UmbfyConfigurationValidationResult.Success()
            : UmbfyConfigurationValidationResult.Failure(
                (result.Failures ?? []).Select(f => new UmbfyConfigurationValidationError("general", f)).ToArray()));
    }

    public Task SaveAsync(UmbfyPackageConfigurationValue configuration, CancellationToken cancellationToken = default)
    {
        EnvironmentManagerOptions candidate = Map(configuration.Values, _options.CurrentValue);
        ValidateOptionsResult result = _validator.Validate(Options.DefaultName, candidate);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(string.Join("; ", result.Failures ?? []));
        }

        _overrideStore.Set(candidate);
        _cache.TryRemove(Options.DefaultName);
        return Task.CompletedTask;
    }

    private static EnvironmentManagerOptions Map(
        IReadOnlyDictionary<string, object?> values,
        EnvironmentManagerOptions fallback) =>
        new()
        {
            Enabled = ReadBool(values, "enabled") ?? fallback.Enabled,
        };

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
}
