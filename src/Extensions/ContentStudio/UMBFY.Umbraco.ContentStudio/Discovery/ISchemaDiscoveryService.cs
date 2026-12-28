using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.Discovery;

public interface ISchemaDiscoveryService
{
    Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default);
}
