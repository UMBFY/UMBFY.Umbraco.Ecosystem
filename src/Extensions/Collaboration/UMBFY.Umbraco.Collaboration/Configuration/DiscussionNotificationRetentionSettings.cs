using System.Text.Json;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>Site-wide retention policy persisted in Umbraco's uncached database key/value repository.
/// Appsettings supply the defaults until a user with Hub settings access changes the policy.</summary>
public sealed class DiscussionNotificationRetentionSettings(
    IKeyValueService keyValues, IOptionsMonitor<DiscussionNotificationRetentionOptions> defaults)
{
    public const string StorageKey = "UMBFY.Collaboration.NotificationRetention";

    public int IntervalMinutes => defaults.CurrentValue.IntervalMinutes;

    public DiscussionNotificationRetentionOptions Get()
    {
        DiscussionNotificationRetentionOptions fallback = defaults.CurrentValue;
        string? raw = keyValues.GetValue(StorageKey);
        if (raw is null)
        {
            return fallback;
        }

        // Never substitute a potentially shorter default when the stored policy is unreadable.
        Policy policy = JsonSerializer.Deserialize<Policy>(raw)
            ?? throw new InvalidOperationException("Collaboration notification retention policy is missing.");
        var current = new DiscussionNotificationRetentionOptions
        {
            Enabled = policy.Enabled,
            RetentionDays = policy.RetentionDays,
            IntervalMinutes = fallback.IntervalMinutes,
        };
        if (!current.IsValid)
        {
            throw new InvalidOperationException("Collaboration notification retention policy is invalid.");
        }

        return current;
    }

    public void Save(DiscussionNotificationRetentionOptions policy)
    {
        if (!policy.IsValid)
        {
            throw new ArgumentOutOfRangeException(nameof(policy), "Invalid notification retention policy.");
        }

        keyValues.SetValue(StorageKey, JsonSerializer.Serialize(new Policy
        {
            Enabled = policy.Enabled,
            RetentionDays = policy.RetentionDays,
        }));
    }

    private sealed class Policy
    {
        public Policy() { }

        public required bool Enabled { get; init; }
        public required int RetentionDays { get; init; }
    }
}
