using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.Collaboration.HubConfiguration;

public sealed class CollaborationConfigurationProvider : IUmbfyPackageConfigurationProvider
{
    private readonly IOptionsMonitor<CollaborationOptions> _options;
    private readonly UmbfyOptionsOverrideStore<CollaborationOptions> _collaborationStore;
    private readonly UmbfyOptionsOverrideStore<PresenceOptions> _presenceStore;
    private readonly UmbfyOptionsOverrideStore<DistributedCollaborationOptions> _distributedStore;
    private readonly UmbfyOptionsOverrideStore<CollaborationPrivacyOptions> _privacyStore;
    private readonly IOptionsMonitorCache<CollaborationOptions> _collaborationCache;
    private readonly IOptionsMonitorCache<PresenceOptions> _presenceCache;
    private readonly IOptionsMonitorCache<DistributedCollaborationOptions> _distributedCache;
    private readonly IOptionsMonitorCache<CollaborationPrivacyOptions> _privacyCache;

    public CollaborationConfigurationProvider(
        IOptionsMonitor<CollaborationOptions> options,
        UmbfyOptionsOverrideStore<CollaborationOptions> collaborationStore,
        UmbfyOptionsOverrideStore<PresenceOptions> presenceStore,
        UmbfyOptionsOverrideStore<DistributedCollaborationOptions> distributedStore,
        UmbfyOptionsOverrideStore<CollaborationPrivacyOptions> privacyStore,
        IOptionsMonitorCache<CollaborationOptions> collaborationCache,
        IOptionsMonitorCache<PresenceOptions> presenceCache,
        IOptionsMonitorCache<DistributedCollaborationOptions> distributedCache,
        IOptionsMonitorCache<CollaborationPrivacyOptions> privacyCache)
    {
        _options = options;
        _collaborationStore = collaborationStore;
        _presenceStore = presenceStore;
        _distributedStore = distributedStore;
        _privacyStore = privacyStore;
        _collaborationCache = collaborationCache;
        _presenceCache = presenceCache;
        _distributedCache = distributedCache;
        _privacyCache = privacyCache;
    }

    public string PackageId => CollaborationConstants.PackageId;

    public bool HasConfiguration => true;

    public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new UmbfyPackageConfigurationDefinition
        {
            PackageId = PackageId,
            Title = "Collaboration",
            Description = "Configure presence, distributed realtime, and privacy defaults.",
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
                    Id = "presence",
                    Name = "Presence",
                    Fields =
                    [
                        Int("presence.heartbeatIntervalSeconds", "Heartbeat interval (seconds)", 1, 3600),
                        Int("presence.awayAfterSeconds", "Away after (seconds)", 1, 7200),
                        Int("presence.sessionExpiresAfterSeconds", "Session expires after (seconds)", 1, 7200),
                        Int("presence.cleanupIntervalSeconds", "Cleanup interval (seconds)", 1, 3600),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "distributed",
                    Name = "Distributed",
                    Fields =
                    [
                        Bool("distributed.enabled", "Enabled"),
                        new UmbfyConfigurationField
                        {
                            Key = "distributed.connectionString",
                            Label = "Connection string",
                            Description = "Secret. Leave blank to keep the existing value. Hub never returns the raw secret.",
                            Type = UmbfyConfigurationFieldType.Secret,
                            Sensitive = true,
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "distributed.connectionStringName",
                            Label = "Connection string name",
                            Type = UmbfyConfigurationFieldType.String,
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "distributed.keyPrefix",
                            Label = "Key prefix",
                            Type = UmbfyConfigurationFieldType.String,
                            Required = true,
                        },
                        new UmbfyConfigurationField
                        {
                            Key = "distributed.instanceName",
                            Label = "Instance name",
                            Type = UmbfyConfigurationFieldType.String,
                        },
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "privacy",
                    Name = "Privacy",
                    Fields =
                    [
                        Bool("privacy.showResourceNames", "Show resource names"),
                        Bool("privacy.showEditingState", "Show editing state"),
                    ],
                },
            ],
        });
    }

    public Task<UmbfyPackageConfigurationValue> GetAsync(CancellationToken cancellationToken = default)
    {
        CollaborationOptions o = _options.CurrentValue;
        bool connectionStringConfigured = !string.IsNullOrWhiteSpace(o.Distributed.ConnectionString)
            || !string.IsNullOrWhiteSpace(o.Distributed.ConnectionStringName);

        return Task.FromResult(new UmbfyPackageConfigurationValue
        {
            PackageId = PackageId,
            Values = new Dictionary<string, object?>
            {
                ["enabled"] = o.Enabled,
                ["presence.heartbeatIntervalSeconds"] = (int)o.Presence.HeartbeatInterval.TotalSeconds,
                ["presence.awayAfterSeconds"] = (int)o.Presence.AwayAfter.TotalSeconds,
                ["presence.sessionExpiresAfterSeconds"] = (int)o.Presence.SessionExpiresAfter.TotalSeconds,
                ["presence.cleanupIntervalSeconds"] = (int)o.Presence.CleanupInterval.TotalSeconds,
                ["distributed.enabled"] = o.Distributed.Enabled,
                ["distributed.connectionStringConfigured"] = connectionStringConfigured,
                ["distributed.connectionStringName"] = o.Distributed.ConnectionStringName,
                ["distributed.keyPrefix"] = o.Distributed.KeyPrefix,
                ["distributed.instanceName"] = o.Distributed.InstanceName,
                ["privacy.showResourceNames"] = o.Privacy.ShowResourceNames,
                ["privacy.showEditingState"] = o.Privacy.ShowEditingState,
            },
        });
    }

    public Task<UmbfyConfigurationValidationResult> ValidateAsync(
        UmbfyPackageConfigurationValue configuration,
        CancellationToken cancellationToken = default)
    {
        CollaborationOptions candidate = Map(configuration.Values, _options.CurrentValue);
        List<UmbfyConfigurationValidationError> errors = [];

        try
        {
            candidate.Presence.Validate();
        }
        catch (InvalidOperationException ex)
        {
            errors.Add(new UmbfyConfigurationValidationError("presence", ex.Message));
        }

        try
        {
            candidate.Distributed.Validate();
        }
        catch (InvalidOperationException ex)
        {
            errors.Add(new UmbfyConfigurationValidationError("distributed", ex.Message));
        }

        if (errors.Count > 0)
        {
            return Task.FromResult(UmbfyConfigurationValidationResult.Failure(errors.ToArray()));
        }

        return Task.FromResult(UmbfyConfigurationValidationResult.Success());
    }

    public Task SaveAsync(UmbfyPackageConfigurationValue configuration, CancellationToken cancellationToken = default)
    {
        CollaborationOptions candidate = Map(configuration.Values, _options.CurrentValue);
        candidate.Presence.Validate();
        candidate.Distributed.Validate();

        _collaborationStore.Set(candidate);
        _presenceStore.Set(candidate.Presence);
        _distributedStore.Set(candidate.Distributed);
        _privacyStore.Set(candidate.Privacy);

        _collaborationCache.TryRemove(Options.DefaultName);
        _presenceCache.TryRemove(Options.DefaultName);
        _distributedCache.TryRemove(Options.DefaultName);
        _privacyCache.TryRemove(Options.DefaultName);

        return Task.CompletedTask;
    }

    private static CollaborationOptions Map(IReadOnlyDictionary<string, object?> values, CollaborationOptions fallback)
    {
        string? incomingConnectionString = ReadString(values, "distributed.connectionString");
        string? connectionString = string.IsNullOrWhiteSpace(incomingConnectionString)
            ? fallback.Distributed.ConnectionString
            : incomingConnectionString;

        return new CollaborationOptions
        {
            Enabled = ReadBool(values, "enabled") ?? fallback.Enabled,
            Presence = new PresenceOptions
            {
                HeartbeatInterval = Seconds(values, "presence.heartbeatIntervalSeconds", fallback.Presence.HeartbeatInterval),
                AwayAfter = Seconds(values, "presence.awayAfterSeconds", fallback.Presence.AwayAfter),
                SessionExpiresAfter = Seconds(values, "presence.sessionExpiresAfterSeconds", fallback.Presence.SessionExpiresAfter),
                CleanupInterval = Seconds(values, "presence.cleanupIntervalSeconds", fallback.Presence.CleanupInterval),
            },
            Distributed = new DistributedCollaborationOptions
            {
                Enabled = ReadBool(values, "distributed.enabled") ?? fallback.Distributed.Enabled,
                ConnectionString = connectionString,
                ConnectionStringName = ReadString(values, "distributed.connectionStringName") ?? fallback.Distributed.ConnectionStringName,
                KeyPrefix = ReadString(values, "distributed.keyPrefix") ?? fallback.Distributed.KeyPrefix,
                InstanceName = ReadString(values, "distributed.instanceName") ?? fallback.Distributed.InstanceName,
            },
            Privacy = new CollaborationPrivacyOptions
            {
                ShowResourceNames = ReadBool(values, "privacy.showResourceNames") ?? fallback.Privacy.ShowResourceNames,
                ShowEditingState = ReadBool(values, "privacy.showEditingState") ?? fallback.Privacy.ShowEditingState,
            },
        };
    }

    private static UmbfyConfigurationField Bool(string key, string label) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Boolean };

    private static UmbfyConfigurationField Int(string key, string label, int min, int max) =>
        new() { Key = key, Label = label, Type = UmbfyConfigurationFieldType.Integer, Required = true, Min = min, Max = max };

    private static TimeSpan Seconds(IReadOnlyDictionary<string, object?> values, string key, TimeSpan fallback)
    {
        int? seconds = ReadInt(values, key);
        return seconds is null ? fallback : TimeSpan.FromSeconds(seconds.Value);
    }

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
