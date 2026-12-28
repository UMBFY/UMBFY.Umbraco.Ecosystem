using System.Text.Json;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Configuration;

public sealed class ActivityHistoryOptions
{
    public const string SectionName = "UMBFY:Collaboration:ActivityHistory";
    public bool Enabled { get; init; }
    public int RetentionDays { get; init; } = 90;
    public bool IsValid => RetentionDays is >= 1 and <= 3650;
}

/// <summary>Uncached, database-backed site policy shared by all nodes.</summary>
public sealed class ActivityHistorySettings(IKeyValueService keyValues, IOptionsMonitor<ActivityHistoryOptions> defaults)
{
    private const string StorageKey = "UMBFY.Collaboration.ActivityHistory";

    public ActivityHistoryOptions Get()
    {
        string? value = keyValues.GetValue(StorageKey);
        ActivityHistoryOptions policy = defaults.CurrentValue;
        if (value is not null)
        {
            Policy stored = JsonSerializer.Deserialize<Policy>(value)
                ?? throw new InvalidOperationException("Missing activity history settings.");
            policy = new ActivityHistoryOptions
            {
                Enabled = stored.Enabled, RetentionDays = stored.RetentionDays,
            };
        }
        return policy.IsValid ? policy : throw new InvalidOperationException("Invalid activity history retention.");
    }

    public void Save(ActivityHistoryOptions policy)
    {
        if (!policy.IsValid) throw new ArgumentOutOfRangeException(nameof(policy));
        keyValues.SetValue(StorageKey, JsonSerializer.Serialize(new Policy
        {
            Enabled = policy.Enabled, RetentionDays = policy.RetentionDays,
        }));
    }

    private sealed class Policy
    {
        public Policy() { }
        public required bool Enabled { get; init; }
        public required int RetentionDays { get; init; }
    }
}
