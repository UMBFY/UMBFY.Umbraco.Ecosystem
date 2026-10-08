namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

/// <summary>Persists activated signed license envelopes for offline validation.</summary>
public interface IEnvironmentManagerLicenseStore
{
    Task<string?> GetEnvelopeAsync(CancellationToken cancellationToken = default);

    Task SaveEnvelopeAsync(string envelopeJson, string activatedBy, CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);

    Task<LicenseActivationRecord?> GetActivationRecordAsync(CancellationToken cancellationToken = default);
}

public sealed class LicenseActivationRecord
{
    public required string EnvelopeJson { get; init; }
    public required DateTimeOffset ActivatedUtc { get; init; }
    public required string ActivatedBy { get; init; }
    public string? LicenseId { get; init; }
    public string? Edition { get; init; }
}
