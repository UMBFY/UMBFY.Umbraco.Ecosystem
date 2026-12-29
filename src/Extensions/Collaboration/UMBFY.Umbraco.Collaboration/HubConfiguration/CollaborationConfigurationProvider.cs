using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Shared.Configuration;

namespace UMBFY.Umbraco.Collaboration.HubConfiguration;

public sealed class CollaborationConfigurationProvider : IUmbfyPackageConfigurationProvider
{
    private readonly IOptionsMonitor<CollaborationOptions> _options;
    private readonly DiscussionNotificationRetentionSettings _retention;
    private readonly EditReservationSettings _reservations;
    private readonly ActivityHistorySettings? _activity;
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
        IOptionsMonitorCache<CollaborationPrivacyOptions> privacyCache,
        DiscussionNotificationRetentionSettings retention, EditReservationSettings reservations, ActivityHistorySettings? activity = null)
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
        _retention = retention;
        _reservations = reservations;
        _activity = activity;
    }

    public string PackageId => CollaborationConstants.PackageId;

    public bool HasConfiguration => true;

    public Task<UmbfyPackageConfigurationDefinition> GetDefinitionAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new UmbfyPackageConfigurationDefinition
        {
            PackageId = PackageId,
            Title = "Collaboration",
            Description = "Configure notification history, presence, distributed realtime, and privacy defaults.",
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
                    Id = "notificationRetention",
                    Name = "Notification retention",
                    Description = "Site-wide policy. Automatically removes only read or dismissed inbox notifications older than the chosen number of days (from creation). Unread notifications, discussions and tasks are never deleted. Shortening this period permanently removes eligible history on the next cleanup.",
                    Fields =
                    [
                        Bool("notificationRetention.enabled", "Automatically delete old notifications"),
                        Int("notificationRetention.retentionDays", "Keep notifications for (days)", 1, 3650),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "editReservations",
                    Name = "Edit reservations",
                    Description = "Optional advisory reservations, per saved language. Never blocks native editing, saving or publishing.",
                    Fields =
                    [
                        Bool("editReservations.enabled", "Enable edit reservations"),
                        Int("editReservations.durationMinutes", "Reservation duration (minutes)", 1, 120),
                        Bool("editReservations.autoRenew", "Renew while actively editing"),
                    ],
                },
                new UmbfyConfigurationCategory
                {
                    Id = "activityHistory",
                    Name = "Activity history",
                    Description = "Optional editorial event metadata, not an audit log. Disabling hides history and stops recording; existing records expire under the retention policy.",
                    Fields =
                    [
                        Bool("activityHistory.enabled", "Enable activity history"),
                        Int("activityHistory.retentionDays", "Keep activity for (days)", 1, 3650),
                    ],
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
        DiscussionNotificationRetentionOptions retention = _retention.Get();
        EditReservationOptions reservations = _reservations.Get();
        ActivityHistoryOptions activity = _activity?.Get() ?? new();
        bool connectionStringConfigured = !string.IsNullOrWhiteSpace(o.Distributed.ConnectionString)
            || !string.IsNullOrWhiteSpace(o.Distributed.ConnectionStringName);

        return Task.FromResult(new UmbfyPackageConfigurationValue
        {
            PackageId = PackageId,
            Values = new Dictionary<string, object?>
            {
                ["enabled"] = o.Enabled,
                ["activityHistory.enabled"] = activity.Enabled,
                ["activityHistory.retentionDays"] = activity.RetentionDays,
                ["editReservations.enabled"] = reservations.Enabled,
                ["editReservations.durationMinutes"] = reservations.DurationMinutes,
                ["editReservations.autoRenew"] = reservations.AutoRenew,
                ["notificationRetention.enabled"] = retention.Enabled,
                ["notificationRetention.retentionDays"] = retention.RetentionDays,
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

        if (HasRetentionValues(configuration.Values))
        {
            _ = MapRetention(configuration.Values, _retention.Get(), errors);
        }

        if (HasReservationValues(configuration.Values))
            _ = MapReservations(configuration.Values, _reservations.Get(), errors);

        if (HasActivityValues(configuration.Values))
            _ = MapActivity(configuration.Values, _activity?.Get() ?? new(), errors);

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

        ActivityHistoryOptions? activityPolicy = null;
        if (HasActivityValues(configuration.Values))
        {
            List<UmbfyConfigurationValidationError> errors = [];
            activityPolicy = MapActivity(configuration.Values, _activity?.Get() ?? new(), errors);
            if (errors.Count > 0) throw new InvalidOperationException("Invalid activity history settings.");
        }
        EditReservationOptions? reservationPolicy = null;
        if (HasReservationValues(configuration.Values))
        {
            List<UmbfyConfigurationValidationError> errors = [];
            reservationPolicy = MapReservations(configuration.Values, _reservations.Get(), errors);
            if (errors.Count > 0) throw new InvalidOperationException("Invalid edit reservation settings.");
        }

        if (HasRetentionValues(configuration.Values))
        {
            DiscussionNotificationRetentionOptions current = _retention.Get();
            List<UmbfyConfigurationValidationError> errors = [];
            DiscussionNotificationRetentionOptions next = MapRetention(configuration.Values, current, errors);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException("Invalid notification retention settings.");
            }

            if (next.Enabled != current.Enabled || next.RetentionDays != current.RetentionDays)
            {
                _retention.Save(next);
            }
        }

        if (activityPolicy is not null) _activity?.Save(activityPolicy);
        if (reservationPolicy is not null) _reservations.Save(reservationPolicy);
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

    private static bool HasReservationValues(IReadOnlyDictionary<string, object?> values) =>
        values.ContainsKey("editReservations.enabled") || values.ContainsKey("editReservations.durationMinutes") ||
        values.ContainsKey("editReservations.autoRenew");

    private static EditReservationOptions MapReservations(IReadOnlyDictionary<string, object?> values,
        EditReservationOptions fallback, List<UmbfyConfigurationValidationError> errors)
    {
        bool ReadSetting(string key, bool previous)
        {
            bool? setting = ReadBool(values, key);
            if (values.ContainsKey(key) && setting is null)
                errors.Add(new UmbfyConfigurationValidationError(key, "Choose true or false."));
            return setting ?? previous;
        }

        const string durationKey = "editReservations.durationMinutes";
        int? duration = values.TryGetValue(durationKey, out object? raw) ? raw switch
        {
            int n => n,
            long n when n is >= int.MinValue and <= int.MaxValue => (int)n,
            string str when int.TryParse(str, out int n) => n,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } element
                when element.TryGetInt32(out int n) => n,
            _ => null,
        } : fallback.DurationMinutes;
        if (duration is null or < 1 or > 120)
            errors.Add(new UmbfyConfigurationValidationError(durationKey, "Enter a whole number from 1 to 120 minutes."));
        return new EditReservationOptions
        {
            Enabled = ReadSetting("editReservations.enabled", fallback.Enabled),
            AutoRenew = ReadSetting("editReservations.autoRenew", fallback.AutoRenew),
            DurationMinutes = duration ?? fallback.DurationMinutes,
        };
    }

    private const string RetentionEnabledKey = "notificationRetention.enabled";
    private const string RetentionDaysKey = "notificationRetention.retentionDays";

    private static bool HasRetentionValues(IReadOnlyDictionary<string, object?> values) =>
        values.ContainsKey(RetentionEnabledKey) || values.ContainsKey(RetentionDaysKey);

    private static DiscussionNotificationRetentionOptions MapRetention(
        IReadOnlyDictionary<string, object?> values, DiscussionNotificationRetentionOptions fallback,
        List<UmbfyConfigurationValidationError> errors)
    {
        bool? enabled = ReadBool(values, RetentionEnabledKey);
        if (values.ContainsKey(RetentionEnabledKey) && enabled is null)
        {
            errors.Add(new UmbfyConfigurationValidationError(RetentionEnabledKey, "Choose whether to automatically delete old notifications."));
        }

        int? days = values.TryGetValue(RetentionDaysKey, out object? raw) ? raw switch
        {
            int n => n,
            long n when n is >= int.MinValue and <= int.MaxValue => (int)n,
            string str when int.TryParse(str, out int n) => n,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } element
                when element.TryGetInt32(out int n) => n,
            _ => null,
        } : fallback.RetentionDays;
        if (days is null or < 1 or > 3650)
        {
            errors.Add(new UmbfyConfigurationValidationError(RetentionDaysKey, "Enter a whole number from 1 to 3650 days."));
        }

        return new DiscussionNotificationRetentionOptions
        {
            Enabled = enabled ?? fallback.Enabled,
            RetentionDays = days ?? fallback.RetentionDays,
            IntervalMinutes = fallback.IntervalMinutes,
        };
    }

    private const string ActivityEnabledKey = "activityHistory.enabled";
    private const string ActivityDaysKey = "activityHistory.retentionDays";

    private static bool HasActivityValues(IReadOnlyDictionary<string, object?> values) =>
        values.ContainsKey(ActivityEnabledKey) || values.ContainsKey(ActivityDaysKey);

    private static ActivityHistoryOptions MapActivity(
        IReadOnlyDictionary<string, object?> values, ActivityHistoryOptions fallback,
        List<UmbfyConfigurationValidationError> errors)
    {
        bool? enabled = ReadBool(values, ActivityEnabledKey);
        if (values.ContainsKey(ActivityEnabledKey) && enabled is null)
        {
            errors.Add(new UmbfyConfigurationValidationError(ActivityEnabledKey, "Choose whether to enable activity history."));
        }

        int? days = values.TryGetValue(ActivityDaysKey, out object? raw) ? raw switch
        {
            int n => n,
            long n when n is >= int.MinValue and <= int.MaxValue => (int)n,
            string str when int.TryParse(str, out int n) => n,
            System.Text.Json.JsonElement { ValueKind: System.Text.Json.JsonValueKind.Number } element
                when element.TryGetInt32(out int n) => n,
            _ => null,
        } : fallback.RetentionDays;
        if (days is null or < 1 or > 3650)
        {
            errors.Add(new UmbfyConfigurationValidationError(ActivityDaysKey, "Enter a whole number from 1 to 3650 days."));
        }

        return new ActivityHistoryOptions
        {
            Enabled = enabled ?? fallback.Enabled,
            RetentionDays = days ?? fallback.RetentionDays,
        };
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
