using System.Text.Json;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Collaboration.Configuration;

public sealed class EditReservationOptions
{
    public const string SectionName = "UMBFY:Collaboration:EditReservations";
    public bool Enabled { get; init; }
    public int DurationMinutes { get; init; } = 30;
    public bool AutoRenew { get; init; } = true;
    public bool IsValid => DurationMinutes is >= 1 and <= 120;
}

/// <summary>Uncached, database-backed site policy shared by all nodes.</summary>
public sealed class EditReservationSettings(IKeyValueService keyValues, IOptionsMonitor<EditReservationOptions> defaults)
{
    private const string StorageKey = "UMBFY.Collaboration.EditReservations";

    public EditReservationOptions Get()
    {
        string? value = keyValues.GetValue(StorageKey);
        EditReservationOptions policy = defaults.CurrentValue;
        if (value is not null)
        {
            Policy stored = JsonSerializer.Deserialize<Policy>(value)
                ?? throw new InvalidOperationException("Missing edit reservation settings.");
            policy = new EditReservationOptions
            {
                Enabled = stored.Enabled, DurationMinutes = stored.DurationMinutes, AutoRenew = stored.AutoRenew,
            };
        }
        return policy.IsValid ? policy : throw new InvalidOperationException("Invalid edit reservation duration.");
    }

    public void Save(EditReservationOptions policy)
    {
        if (!policy.IsValid) throw new ArgumentOutOfRangeException(nameof(policy));
        keyValues.SetValue(StorageKey, JsonSerializer.Serialize(new Policy
        {
            Enabled = policy.Enabled, DurationMinutes = policy.DurationMinutes, AutoRenew = policy.AutoRenew,
        }));
    }

    private sealed class Policy
    {
        public Policy() { }
        public required bool Enabled { get; init; }
        public required int DurationMinutes { get; init; }
        public required bool AutoRenew { get; init; }
    }
}
