namespace UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

/// <summary>Credential lifecycle audit. Detail must never contain secrets.</summary>
public sealed class CredentialAuditEntry
{
    public CredentialAuditEntry(
        Guid id,
        Guid environmentId,
        CredentialAuditEventKind eventKind,
        string actor,
        DateTimeOffset occurredUtc,
        string? detail = null)
    {
        Id = id;
        EnvironmentId = environmentId;
        EventKind = eventKind;
        Actor = string.IsNullOrWhiteSpace(actor) ? "unknown" : actor.Trim();
        OccurredUtc = occurredUtc;
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
    }

    public Guid Id { get; }
    public Guid EnvironmentId { get; }
    public CredentialAuditEventKind EventKind { get; }
    public string Actor { get; }
    public DateTimeOffset OccurredUtc { get; }
    public string? Detail { get; }
}
