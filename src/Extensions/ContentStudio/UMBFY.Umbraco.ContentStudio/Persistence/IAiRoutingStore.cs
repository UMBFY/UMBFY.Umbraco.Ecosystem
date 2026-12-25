using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface IAiRoutingStore
{
    Task<AiDefaultsDto?> GetDefaultsAsync(Guid siteRootKey, CancellationToken cancellationToken = default);

    /// <summary>Revision 0 expects that there is no row yet. False when somebody else changed it first.</summary>
    Task<bool> SaveDefaultsAsync(AiDefaultsDto defaults, int expectedRevision, CancellationToken cancellationToken = default);

    /// <summary>The ids of the AI packages that are switched off.</summary>
    Task<IReadOnlySet<string>> ListDisabledConnectorsAsync(CancellationToken cancellationToken = default);

    Task SetConnectorAsync(AiConnectorDto connector, AiConnectionAuditDto audit, CancellationToken cancellationToken = default);
}
