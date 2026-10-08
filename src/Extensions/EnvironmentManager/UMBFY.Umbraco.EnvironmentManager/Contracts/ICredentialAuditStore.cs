using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface ICredentialAuditStore
{
    Task AppendAsync(CredentialAuditEntry entry, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<CredentialAuditEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DateTimeOffset?> GetLastUsedUtcAsync(Guid environmentId, CancellationToken cancellationToken = default);

    Task<CredentialAuditEntry?> GetLatestAsync(
        Guid environmentId,
        CredentialAuditEventKind? kind = null,
        CancellationToken cancellationToken = default);
}
